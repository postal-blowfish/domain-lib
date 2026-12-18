using System.Collections.Generic;
using DomainLib.Map;
using Godot;

namespace DomainLib;

/// <summary>
/// The main screen: the map fills the window, the dice log floats over its lower-right corner, and a menu
/// bar is docked along the bottom (hiding off the edge when auto-hide is on).
/// Minimizing the log hides the panel and shows a dice icon in its place; clicking the icon brings it back.
/// The log keeps its history either way, because the panel is only hidden, never freed.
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

        BuildFileMenu(GetNode<PopupMenu>("MenuDock/Menus/File"));
        BuildMapMenu(GetNode<PopupMenu>("MenuDock/Menus/Map"));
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
        menu.IdPressed += id => { if (id == (int)FileItem.Quit) GetTree().Quit(); };
    }

    private void BuildMapMenu(PopupMenu menu)
    {
        _switchMenu = new PopupMenu { Name = "SwitchMap" };
        _switchMenu.AboutToPopup += FillSwitchMenu;
        _switchMenu.IndexPressed += i =>
        {
            if (i < 0 || i >= _mapPaths.Count) return;
            if (_mapView.LoadMap(_mapPaths[(int)i]) is { } error) GD.PushWarning(error);
        };
        menu.AddSubmenuNodeItem("Switch Map", _switchMenu, (int)MapItem.Switch);
        AddPlaceholder(menu, "Edit Map", (int)MapItem.Edit);
        AddPlaceholder(menu, "New Map...", (int)MapItem.New);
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
