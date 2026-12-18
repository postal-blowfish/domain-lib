using System;
using System.Collections.Generic;
using DomainLib.Editor;
using DomainLib.Map;
using DomainLib.Play;
using Godot;

namespace DomainLib;

/// <summary>
/// The main screen: the map fills the window, the dice log floats over its lower-right corner, and a menu
/// bar is docked along the bottom (hiding off the edge when auto-hide is on).
/// Minimizing the log hides the panel and shows a dice icon in its place; clicking the icon brings it back.
/// The log keeps its history either way, because the panel is only hidden, never freed.
/// Map > Edit Map and New Map open the map editor panel on the left; leaving the editor, switching maps,
/// starting another map or quitting with unsaved edits asks whether to save them first.
/// </summary>
public partial class MainScreen : Control
{
    private const float CornerMargin = 12f;
    private const string NotBuiltYet = "Not built yet.";

    private enum FileItem { SaveState, LoadState, Quit }
    private enum MapItem { Switch, Edit, New }
    private enum ViewItem { Fit, Terrain, Grid, DiceLog, AutoHide }

    private MapView _mapView = null!;
    private LogWindow _log = null!;
    private Button _icon = null!;
    private MenuDock _dock = null!;
    private Control _edge = null!;
    private PopupMenu _viewMenu = null!;
    private PopupMenu _switchMenu = null!;
    private readonly List<string> _mapPaths = new();
    private float _logHeight;
    private float _iconHeight;
    private MapEditor _editor = null!;
    private TokenPlay _play = null!;
    private float _barHeight;
    private PopupMenu _mapMenu = null!;

    public override void _Ready()
    {
        _mapView = GetNode<MapView>("MapView");
        _log = GetNode<LogWindow>("LogWindow");
        _icon = GetNode<Button>("LogIcon");
        _dock = GetNode<MenuDock>("MenuDock");
        _logHeight = _log.OffsetBottom - _log.OffsetTop;
        _iconHeight = _icon.OffsetBottom - _icon.OffsetTop;

        _log.MinimizeRequested += Minimize;
        _icon.Pressed += Restore;
        _icon.Visible = !_log.Visible;
        _edge = GetNode<Control>("MenuEdge");
        _edge.GuiInput += OnEdgeInput;

        _editor = GetNode<MapEditor>("MapEditor");
        _editor.Init(_mapView);
        _editor.DoneRequested += () => GuardUnsaved(_editor.Close);
        _play = GetNode<TokenPlay>("ActionBar");
        _play.Init(_mapView, _log.Note);
        _barHeight = _play.OffsetBottom - _play.OffsetTop;
        // Quitting goes through the unsaved-changes check too.
        GetTree().AutoAcceptQuit = false;

        BuildFileMenu(GetNode<PopupMenu>("MenuDock/Menus/File"));
        BuildMapMenu(_mapMenu = GetNode<PopupMenu>("MenuDock/Menus/Map"));
        BuildViewMenu(_viewMenu = GetNode<PopupMenu>("MenuDock/Menus/View"));

        // A menu bar along the bottom opens its menus upward, so they don't cover the bar.
        foreach (var name in new[] { "File", "Map", "View" })
        {
            var menu = GetNode<PopupMenu>("MenuDock/Menus/" + name);
            menu.AboutToPopup += () => Callable.From(() => OpenAboveBar(menu)).CallDeferred();
        }
    }

    private void OpenAboveBar(PopupMenu menu)
    {
        float barTop = _dock.GetGlobalRect().Position.Y;   // popups are embedded, so viewport coordinates
        menu.Position = new Vector2I(menu.Position.X, Mathf.Max(0, (int)barTop - menu.Size.Y));
    }

    public override void _Process(double delta)
    {
        // The log and its icon sit in the corner just above the menu bar, and move up as it rolls in.
        float bottom = -CornerMargin - _dock.VisibleHeight;
        _log.OffsetBottom = bottom;
        _log.OffsetTop = bottom - _logHeight;
        _icon.OffsetBottom = bottom;
        _icon.OffsetTop = bottom - _iconHeight;
        _play.OffsetBottom = bottom;
        _play.OffsetTop = bottom - _barHeight;

        // The edge hint shows only while the bar is tucked away, fading out as it rolls in.
        _edge.Modulate = new Color(1, 1, 1, 1 - _dock.Shown);
    }

    // ---- Dice log -----------------------------------------------------------------------------

    public bool LogOpen => _log.Visible;

    public void Minimize() => SetLogOpen(false);

    public void Restore() => SetLogOpen(true);

    private void SetLogOpen(bool open)
    {
        _log.Visible = open;
        _icon.Visible = !open;
        if (open) _log.FocusInput();
        _viewMenu?.SetItemChecked(_viewMenu.GetItemIndex((int)ViewItem.DiceLog), open);
    }

    // ---- Menus --------------------------------------------------------------------------------

    private static void AddPlaceholder(PopupMenu menu, string label, int id)
    {
        menu.AddItem(label, id);
        int index = menu.GetItemIndex(id);
        menu.SetItemDisabled(index, true);
        menu.SetItemTooltip(index, NotBuiltYet);
    }

    private void BuildFileMenu(PopupMenu menu)
    {
        // File is for saving and loading map states (token positions, effects...); that isn't built yet.
        AddPlaceholder(menu, "Save Map State...", (int)FileItem.SaveState);
        AddPlaceholder(menu, "Load Map State...", (int)FileItem.LoadState);
        menu.AddSeparator();
        menu.AddItem("Quit", (int)FileItem.Quit);
        menu.IdPressed += id => { if (id == (int)FileItem.Quit) RequestQuit(); };
    }

    private void BuildMapMenu(PopupMenu menu)
    {
        _switchMenu = new PopupMenu { Name = "SwitchMap" };
        _switchMenu.AboutToPopup += FillSwitchMenu;
        _switchMenu.IndexPressed += i =>
        {
            if (i < 0 || i >= _mapPaths.Count) return;
            string path = _mapPaths[(int)i];
            GuardUnsaved(() =>
            {
                _editor.Close();
                if (_mapView.LoadMap(path) is { } error) ShowError(error);
            });
        };
        menu.AddSubmenuNodeItem("Switch Map", _switchMenu, (int)MapItem.Switch);
        menu.AddItem("Edit Map", (int)MapItem.Edit);
        menu.AddItem("New Map...", (int)MapItem.New);
        menu.AboutToPopup += () =>
            menu.SetItemDisabled(menu.GetItemIndex((int)MapItem.Edit), _editor.IsOpen || _mapView.CurrentPath is null);
        menu.IdPressed += id =>
        {
            switch ((MapItem)(int)id)
            {
                case MapItem.Edit: EditCurrentMap(); break;
                case MapItem.New: GuardUnsaved(() => { _editor.Close(); _play.Select(null); PickNewMapImage(); }); break;
            }
        };
    }

    // ---- Map editor ---------------------------------------------------------------------------

    public MapEditor Editor => _editor;
    public TokenPlay Play => _play;

    public void EditCurrentMap()
    {
        if (_editor.IsOpen || _mapView.CurrentPath is not { } path) return;
        _play.Select(null);
        if (_editor.OpenExisting(path) is { } error) ShowError(error);
    }

    private void PickNewMapImage()
    {
        var dialog = new FileDialog
        {
            Title = "New Map: choose the map image",
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            Filters = ["*.png, *.jpg, *.jpeg, *.webp ; Images"],
            UseNativeDialog = false,
        };
        dialog.FileSelected += file => { dialog.QueueFree(); AskNewMapName(file); };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(900, 600));
    }

    private void AskNewMapName(string imageFile)
    {
        var dialog = new ConfirmationDialog { Title = "New Map", OkButtonText = "Create" };
        var box = new VBoxContainer();
        box.AddChild(new Label { Text = "Map name:" });
        var name = new LineEdit { Text = System.IO.Path.GetFileNameWithoutExtension(imageFile), SelectAllOnFocus = true, CustomMinimumSize = new Vector2(320, 0) };
        box.AddChild(name);
        dialog.AddChild(box);
        dialog.RegisterTextEnter(name);
        dialog.Confirmed += () =>
        {
            dialog.QueueFree();
            if (_editor.OpenNew(name.Text, imageFile) is { } error) ShowError(error);
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
        name.GrabFocus();
    }

    /// <summary>
    /// Runs an action that leaves the map being edited. With unsaved edits, asks first: Save (then go on),
    /// Discard (go on without saving) or Cancel (stay).
    /// </summary>
    public void GuardUnsaved(Action proceed)
    {
        if (!_editor.HasUnsavedChanges) { proceed(); return; }
        var dialog = new ConfirmationDialog
        {
            Title = "Unsaved changes",
            DialogText = $"The map has unsaved changes. Save them first?",
            OkButtonText = "Save",
        };
        dialog.AddButton("Discard", right: false, action: "discard");
        dialog.Confirmed += () =>
        {
            dialog.QueueFree();
            if (_editor.Save() is { } error) ShowError(error);
            else proceed();
        };
        dialog.CustomAction += action =>
        {
            if (action != "discard") return;
            dialog.QueueFree();
            proceed();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    private void ShowError(string message)
    {
        var dialog = new AcceptDialog { Title = "Map", DialogText = message };
        dialog.Confirmed += dialog.QueueFree;
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    public void RequestQuit() => GuardUnsaved(() => GetTree().Quit());

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) RequestQuit();
    }

    private void FillSwitchMenu()
    {
        _switchMenu.Clear();
        _mapPaths.Clear();
        foreach (var path in MapView.AvailableMaps())
        {
            _mapPaths.Add(path);
            string name = path[(path.LastIndexOf('/') + 1)..].Replace(".map.json", "");
            _switchMenu.AddRadioCheckItem(name);
            _switchMenu.SetItemChecked(_switchMenu.ItemCount - 1, path == _mapView.CurrentPath);
        }
        if (_mapPaths.Count == 0)
        {
            _switchMenu.AddItem("No maps found");
            _switchMenu.SetItemDisabled(0, true);
        }
    }

    private void BuildViewMenu(PopupMenu menu)
    {
        menu.AddItem("Fit Map to Window", (int)ViewItem.Fit);
        menu.AddSeparator();
        menu.AddCheckItem("Terrain", (int)ViewItem.Terrain);
        menu.AddCheckItem("Grid", (int)ViewItem.Grid);
        menu.AddCheckItem("Dice Log", (int)ViewItem.DiceLog);
        menu.AddSeparator();
        menu.AddCheckItem("Auto-hide Menu Bar", (int)ViewItem.AutoHide);
        Check(menu, ViewItem.Terrain, _mapView.TerrainVisible);
        Check(menu, ViewItem.Grid, _mapView.GridVisible);
        Check(menu, ViewItem.DiceLog, LogOpen);
        Check(menu, ViewItem.AutoHide, _dock.AutoHide);
        menu.IdPressed += id => OnViewItem(menu, (ViewItem)(int)id);
    }

    private static void Check(PopupMenu menu, ViewItem item, bool on) =>
        menu.SetItemChecked(menu.GetItemIndex((int)item), on);

    private static bool Toggle(PopupMenu menu, ViewItem item)
    {
        int index = menu.GetItemIndex((int)item);
        bool on = !menu.IsItemChecked(index);
        menu.SetItemChecked(index, on);
        return on;
    }

    private void OnViewItem(PopupMenu menu, ViewItem item)
    {
        switch (item)
        {
            case ViewItem.Fit: _mapView.FitToView(); break;
            case ViewItem.Terrain: _mapView.TerrainVisible = Toggle(menu, item); break;
            case ViewItem.Grid: _mapView.GridVisible = Toggle(menu, item); break;
            case ViewItem.DiceLog: SetLogOpen(!LogOpen); break;
            case ViewItem.AutoHide:
                _dock.AutoHide = Toggle(menu, item);
                _edge.Visible = _dock.AutoHide;
                break;
        }
    }

    private void OnEdgeInput(InputEvent e)
    {
        if (e is InputEventScreenTouch { Pressed: true } or InputEventMouseButton { Pressed: true })
            _dock.Reveal();
    }
}
