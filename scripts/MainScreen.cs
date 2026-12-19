using System;
using System.Collections.Generic;
using DomainLib.Editor;
using DomainLib.Map;
using Domain.Map;
using DomainLib.Play;
using Godot;

namespace DomainLib;

/// <summary>
/// The main screen: the map fills the window, the dice log floats over its lower-right corner, and a menu
/// bar is docked along the bottom (hiding off the edge when auto-hide is on).
/// Minimizing the log hides the panel and shows a dice icon in its place; clicking the icon brings it back.
/// The log keeps its history either way, because the panel is only hidden, never freed.
/// Map > Edit Map and New Map open the map editor panel on the left; leaving the editor, switching maps,
/// starting another map or quitting with unsaved edits asks whether to save them first. The Map menu also
/// opens a map file from anywhere on disk, and renames, duplicates and deletes maps (see <see cref="MapLibrary"/>).
/// </summary>
public partial class MainScreen : Control
{
    private const float CornerMargin = 12f;
    private const string NotBuiltYet = "Not built yet.";

    private enum FileItem { SaveState, LoadState, Quit }
    private enum MapItem { Switch, Open, Edit, New, Rename, Duplicate, Delete }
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
        // The log starts minimized to its dice icon, so the keyboard goes to the map (WASD pans straight away).
        _log.Visible = false;
        _icon.Visible = true;
        GetViewport().GuiReleaseFocus();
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
        else if (GetViewport().GuiGetFocusOwner() is { } focus && _log.IsAncestorOf(focus)) GetViewport().GuiReleaseFocus();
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
            SwitchTo(_mapPaths[(int)i]);
        };
        menu.AddSubmenuNodeItem("Switch Map", _switchMenu, (int)MapItem.Switch);
        menu.AddItem("Open Map File...", (int)MapItem.Open);
        menu.SetItemTooltip(menu.GetItemIndex((int)MapItem.Open), "Open a .map.json file from anywhere on disk");
        menu.AddSeparator();
        menu.AddItem("Edit Map", (int)MapItem.Edit);
        menu.AddItem("New Map...", (int)MapItem.New);
        menu.AddSeparator();
        menu.AddItem("Rename Map...", (int)MapItem.Rename);
        menu.AddItem("Duplicate Map", (int)MapItem.Duplicate);
        menu.AddItem("Delete Map...", (int)MapItem.Delete);
        menu.AboutToPopup += () =>
        {
            var path = _mapView.CurrentPath;
            bool mine = path is not null && MapLibrary.SourceOf(path) == MapSource.User;
            void Enable(MapItem item, bool on, string whyNot)
            {
                int index = menu.GetItemIndex((int)item);
                menu.SetItemDisabled(index, !on);
                menu.SetItemTooltip(index, on ? "" : whyNot);
            }
            const string closeEditor = "Close the map editor first.";
            Enable(MapItem.Edit, !_editor.IsOpen && path is not null, _editor.IsOpen ? "Already editing." : "No map is open.");
            Enable(MapItem.Rename, !_editor.IsOpen && mine, _editor.IsOpen ? closeEditor : "Only maps in your maps folder can be renamed. Duplicate this one first.");
            Enable(MapItem.Duplicate, !_editor.IsOpen && path is not null, closeEditor);
            Enable(MapItem.Delete, !_editor.IsOpen && mine, _editor.IsOpen ? closeEditor : "Only maps in your maps folder can be deleted. Built-in maps stay.");
        };
        menu.IdPressed += id =>
        {
            switch ((MapItem)(int)id)
            {
                case MapItem.Open: GuardUnsaved(() => { _editor.Close(); PickMapFile(); }); break;
                case MapItem.Edit: EditCurrentMap(); break;
                case MapItem.New: GuardUnsaved(() => { _editor.Close(); _play.Select(null); PickNewMapImage(); }); break;
                case MapItem.Rename: AskRename(); break;
                case MapItem.Duplicate: DuplicateCurrent(); break;
                case MapItem.Delete: AskDelete(); break;
            }
        };
    }

    private void SwitchTo(string path) => GuardUnsaved(() =>
    {
        _editor.Close();
        if (_mapView.LoadMap(path) is { } error) ShowError(error);
    });

    private void PickMapFile()
    {
        var dialog = new FileDialog
        {
            Title = "Open Map File",
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            Filters = ["*.map.json ; Map files"],
            UseNativeDialog = false,
        };
        dialog.FileSelected += file =>
        {
            dialog.QueueFree();
            if (_mapView.LoadMap(file.Replace('\\', '/')) is { } error) ShowError(error);
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(900, 600));
    }

    /// <summary>Asks for a new name for the current map (one of the player's).</summary>
    public void AskRename()
    {
        if (_mapView.CurrentPath is not { } path || _mapView.Map is not { } map) return;
        var dialog = new ConfirmationDialog { Title = "Rename Map", OkButtonText = "Rename" };
        var box = new VBoxContainer();
        box.AddChild(new Label { Text = "New name:" });
        var name = new LineEdit { Text = map.Name, SelectAllOnFocus = true, CustomMinimumSize = new Vector2(320, 0) };
        box.AddChild(name);
        dialog.AddChild(box);
        dialog.RegisterTextEnter(name);
        dialog.Confirmed += () =>
        {
            dialog.QueueFree();
            try { RenameCurrent(name.Text); }
            catch (MapException e) { ShowError(e.Message); }
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
        name.GrabFocus();
    }

    /// <summary>Renames the current map and shows it again. Throws <see cref="MapException"/>.</summary>
    public void RenameCurrent(string newName)
    {
        if (_mapView.CurrentPath is not { } path) return;
        string renamed = MapLibrary.Rename(path, newName);
        if (_mapView.LoadMap(renamed) is { } error) ShowError(error);
        _log.Note($"Renamed the map to {_mapView.Map?.Name}.");
    }

    /// <summary>Copies the current map into the player's maps folder and switches to the copy.</summary>
    public void DuplicateCurrent()
    {
        if (_mapView.CurrentPath is not { } path) return;
        try
        {
            string copy = MapLibrary.Duplicate(path);
            if (_mapView.LoadMap(copy) is { } error) ShowError(error);
            else _log.Note($"Duplicated the map as {_mapView.Map?.Name}.");
        }
        catch (MapException e) { ShowError(e.Message); }
    }

    /// <summary>Asks before deleting the current map (one of the player's).</summary>
    public void AskDelete()
    {
        if (_mapView.CurrentPath is not { } path || _mapView.Map is not { } map) return;
        var dialog = new ConfirmationDialog
        {
            Title = "Delete Map",
            DialogText = $"Delete \"{map.Name}\"?\n\nThis removes the map file from your maps folder, and its image if no other map uses it. It can't be undone.",
            OkButtonText = "Delete",
        };
        dialog.Confirmed += () => { dialog.QueueFree(); DeleteCurrent(); };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    /// <summary>Deletes the current map (no question asked; see <see cref="AskDelete"/>) and shows the starter map.</summary>
    public void DeleteCurrent()
    {
        if (_mapView.CurrentPath is not { } path || _mapView.Map is not { } map) return;
        try
        {
            string name = map.Name;
            MapLibrary.Delete(path);
            _log.Note($"Deleted the map {name}.");
            if (_mapView.LoadMap(MapLibrary.StartupPath()) is { } error) ShowError(error);
        }
        catch (MapException e) { ShowError(e.Message); }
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
        var entries = MapLibrary.All();
        // A map opened from elsewhere on disk is listed too while it's the one showing.
        if (_mapView.CurrentPath is { } current && MapLibrary.SourceOf(current) == MapSource.External)
            entries.Insert(0, new MapEntry(current, _mapView.Map?.Name ?? MapLibrary.SlugOf(current), MapSource.External));
        foreach (var entry in entries)
        {
            _mapPaths.Add(entry.Path);
            string tag = entry.Source switch { MapSource.BuiltIn => "  (built-in)", MapSource.External => "  (file)", _ => "" };
            _switchMenu.AddRadioCheckItem(entry.Name + tag);
            int index = _switchMenu.ItemCount - 1;
            _switchMenu.SetItemChecked(index, entry.Path == _mapView.CurrentPath);
            _switchMenu.SetItemTooltip(index, entry.Path);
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
