using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using DomainLib.Play;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Shows a map: background image, terrain tint, grid and tokens, all inside one "World" node so zoom and
/// pan move them together.
/// <list type="bullet">
/// <item>Pan: right- or middle-drag starting on an empty cell, hold Shift and move the mouse, WASD or the
/// arrow keys (unless typing in the log), or a one-finger drag starting on an empty cell.</item>
/// <item>Zoom: mouse wheel or trackpad pinch around the cursor, two-finger pinch around the fingers.</item>
/// </list>
/// The left button is kept free for tokens in play; in edit mode a left drag paints (see <see cref="EditMode"/>).
/// A subtle highlight marks the cell under the cursor. The map isn't held to the screen edges: any point of it, edges
/// included, can be brought to the centre of the view, but no further, so the map can't be lost.
/// The map data itself (states, inhabitants, effects) lives in <see cref="BattleMap"/>.
/// </summary>
public partial class MapView : Control
{
    private const string TokenFolder = "res://data/tokens/";
    private const float MaxZoom = 4f;
    private const float ZoomStep = 1.15f;
    private const float GridLinePixels = 1f;       // the grid
    private const float OutlinePixels = 1.5f;      // cursor and selection outlines
    private const float WallPixels = 3f;           // edges between impassable and open ground
    private const float KeyPanSpeed = 700f;   // screen pixels per second

    // Demo setup for the arena until there is a scenario file: who stands where, how far each moves in a
    // turn (arbitrary values for now), and one area effect. Each token gets a new permanent id.
    private static readonly (string Name, string Image, int Col, int Row, int Speed)[] DemoTokens =
    [
        ("Knight", "token_knight.png", 11, 20, 5),
        ("Cleric", "token_cleric.png", 12, 21, 5),
        ("Mage", "token_mage.png", 13, 20, 6),
        ("Rogue", "token_rogue.png", 9, 18, 7),
        ("Beast", "token_beast.png", 17, 9, 8),
        ("Demon Boss", "token_demon_boss.png", 12, 8, 6),
    ];
    private const float StepSeconds = 0.09f;   // token walk animation, per cell
    private const float ClickSlop = 6f;         // a press that moves further than this is a drag, not a click

    private Node2D _world = null!;
    private Sprite2D _background = null!;
    private TerrainLayer _terrain = null!;
    private WallLayer _walls = null!;
    private HexGridLayer _grid = null!;
    private Node2D _tokens = null!;
    private Label _status = null!;
    private CursorLayer _cursor = null!;
    private bool _terrainWanted = true;
    private bool _editMode;
    private bool _painting;
    private HexCoord? _lastPaintCell;
    private ReachLayer _reach = null!;
    private SelectionLayer _selection = null!;
    private Vector2? _leftPressAt;
    private Vector2? _rightPressAt;   // set while a right press could still be a click (it hasn't dragged)

    private BattleMap? _map;
    private bool _mouseDragging;
    private readonly Dictionary<int, Vector2> _touches = new();
    private bool _touchPanning;
    private float _minZoom = 0.05f;
    private bool _fitted;

    public BattleMap? Map => _map;

    public static Vector2 ToVector(PixelPoint p) => new((float)p.X, (float)p.Y);

    public override void _Ready()
    {
        _world = GetNode<Node2D>("Viewport/World");
        _background = GetNode<Sprite2D>("Viewport/World/Background");
        _terrain = GetNode<TerrainLayer>("Viewport/World/Terrain");
        _walls = GetNode<WallLayer>("Viewport/World/Walls");
        _grid = GetNode<HexGridLayer>("Viewport/World/Grid");
        _tokens = GetNode<Node2D>("Viewport/World/Tokens");
        _status = GetNode<Label>("Viewport/Status");
        _cursor = GetNode<CursorLayer>("Viewport/World/Cursor");
        _reach = GetNode<ReachLayer>("Viewport/World/Reach");
        _selection = GetNode<SelectionLayer>("Viewport/World/Selection");

        var viewport = GetNode<Control>("Viewport");
        viewport.GuiInput += OnViewportInput;
        viewport.Resized += () => { if (!_fitted) FitToView(); };
        viewport.MouseExited += () => ShowHover(null);
        Tip = new CursorTip { Name = "CursorTip" };
        viewport.AddChild(Tip);

        LoadMap(MapLibrary.StartupPath());
    }

    // ---- Public controls (used by the menu bar) -----------------------------------------------

    /// <summary>The res:// path of the map on screen, or null when none loaded.</summary>
    public string? CurrentPath { get; private set; }

    public bool GridVisible { get => _grid.Visible; set => _grid.Visible = value; }
    /// <summary>The View menu's choice for the cell overlays. They always show in edit mode.</summary>
    public bool TerrainVisible
    {
        get => _terrainWanted;
        set { _terrainWanted = value; _terrain.Visible = _walls.Visible = value || _editMode; }
    }

    // ---- Play: tokens and movement -----------------------------------------------------------

    /// <summary>
    /// The game state for the map on screen: its tokens, where they stand and the movement they've spent.
    /// Read it freely; change it only with actions (<see cref="Encounter.Apply"/>).
    /// </summary>
    public Encounter? Encounter { get; private set; }

    /// <summary>A left click (not a drag) in play, with the cell under it (null when off the grid).</summary>
    public event Action<HexCoord?>? CellClicked;
    /// <summary>A right click (not a drag) in play, anywhere on the map.</summary>
    public event Action? RightClicked;
    /// <summary>The cell under the cursor changed (null when off the grid or the cursor left the map).</summary>
    public event Action<HexCoord?>? CellHovered;
    /// <summary>A map was loaded and shown (with a fresh encounter).</summary>
    public event Action? MapShown;

    public ReachLayer ReachOverlay => _reach;
    /// <summary>The readout that follows the mouse over the map.</summary>
    public CursorTip Tip { get; private set; } = null!;
    public SelectionLayer SelectionOverlay => _selection;

    public void SetStatus(string text) => _status.Text = text;

    /// <summary>A token's picture on the map; the node is named after the token's id.</summary>
    public Sprite2D? TokenSprite(string id) => _tokens.GetNodeOrNull<Sprite2D>(id);

    /// <summary>One line about a cell, with tokens by name while the encounter's map is on screen.</summary>
    public string Describe(HexCoord cell) =>
        Encounter is { } e && e.Map == _map ? e.Describe(cell) : _map?.Describe(cell) ?? "";

    /// <summary>Walks a token's sprite along a path of cells, then calls back.</summary>
    public void AnimateMove(string id, IReadOnlyList<HexCoord> path, Action? done = null)
    {
        if (_map is null || TokenSprite(id) is not { } sprite || path.Count == 0) { done?.Invoke(); return; }
        var tween = CreateTween();
        foreach (var cell in path)
            tween.TweenProperty(sprite, "position", ToVector(_map.Layout.CenterOf(cell)), StepSeconds);
        if (done is not null) tween.TweenCallback(Callable.From(done));
    }

    private HexCoord? CellAtScreen(Vector2 screenPoint)
    {
        if (_map is null) return null;
        var local = (screenPoint - _world.Position) / _world.Scale.X;
        return _map.Layout.CellAt(new PixelPoint(local.X, local.Y));
    }

    // ---- Edit mode ----------------------------------------------------------------------------

    /// <summary>Paint strokes in edit mode: started (true = erase, from Ctrl), each cell crossed, ended.</summary>
    public event Action<bool>? StrokeStarted;
    public event Action<HexCoord>? StrokeCell;
    public event Action? StrokeEnded;
    /// <summary>The stroke is taken back (a one-finger stroke became a two-finger pinch).</summary>
    public event Action? StrokeCancelled;

    /// <summary>
    /// In edit mode tokens are hidden, overlays always show, and the left button (or one finger) paints.
    /// Panning and zooming work as in play.
    /// </summary>
    /// <summary>In edit mode, the cursor outlines the brush: 0 = one cell, 1 = the cell and its neighbours.</summary>
    public int BrushRadius { get; set; }

    public bool EditMode
    {
        get => _editMode;
        set
        {
            _editMode = value;
            _tokens.Visible = !value;
            _terrain.Visible = _walls.Visible = _terrainWanted || value;
            if (!value) EndStroke();
        }
    }

    public Texture2D? BackgroundTexture => _background.Texture;

    /// <summary>Shows a map being edited: new grid and overlays, same background, view left where it is.</summary>
    public void ShowWorkingMap(BattleMap map, IReadOnlyCollection<HexCoord>? borderline = null, Texture2D? background = null)
    {
        bool newGrid = _map is null || _map.Layout != map.Layout;
        if (background is not null) _background.Texture = background;
        _map = map;
        _terrain.SetMap(map, borderline);
        _walls.SetMap(map);
        if (newGrid) _grid.SetLayout(map.Layout);
        foreach (var child in _tokens.GetChildren()) child.QueueFree();
        if (background is not null) { _fitted = false; FitToView(); }
    }

    private void StartStroke(Vector2 screenPoint, bool erase)
    {
        _painting = true;
        _lastPaintCell = null;
        StrokeStarted?.Invoke(erase);
        PaintAt(screenPoint);
    }

    private void PaintAt(Vector2 screenPoint)
    {
        if (!_painting || _map is null) return;
        var local = (screenPoint - _world.Position) / _world.Scale.X;
        if (_map.Layout.CellAt(new PixelPoint(local.X, local.Y)) is not { } cell) { _lastPaintCell = null; return; }
        if (cell == _lastPaintCell) return;
        // A fast drag can skip cells between two mouse events; fill in the straight line between them.
        var cells = _lastPaintCell is { } last ? last.LineTo(cell).Skip(1) : [cell];
        foreach (var c in cells)
            if (_map.Layout.Contains(c)) StrokeCell?.Invoke(c);
        _lastPaintCell = cell;
    }

    private void EndStroke()
    {
        if (!_painting) return;
        _painting = false;
        _lastPaintCell = null;
        StrokeEnded?.Invoke();
    }

    /// <summary>Loads a map file and shows it. On failure the current map stays and the reason is returned.</summary>
    public string? LoadMap(string path)
    {
        try
        {
            Show(path, MapLibrary.Read(path));
            return null;
        }
        catch (Exception e) when (e is MapException or InvalidOperationException)
        {
            _status.Text = e.Message;
            return e.Message;
        }
    }

    private void Show(string path, BattleMap map)
    {
        Texture2D? texture = null;
        if (map.Image is { } image)
            texture = LoadImage(MapLibrary.FolderOf(path) + image);
        _background.Texture = texture;
        _terrain.SetMap(map);
        _walls.SetMap(map);
        _grid.SetLayout(map.Layout);
        foreach (var child in _tokens.GetChildren()) { _tokens.RemoveChild(child); child.QueueFree(); }
        Encounter = new Encounter(map);

        // The demo party stands on the starter arena, and on the player's saved copies of it.
        if (MapLibrary.SlugOf(path) == MapLibrary.SlugOf(MapLibrary.StarterMap)) AddDemoSetup(Encounter);

        _map = map;
        CurrentPath = path;
        _status.Text = map.Name;
        _fitted = false;
        FitToView();
        MapShown?.Invoke();
    }

    /// <summary>
    /// Loads a map image. Images Godot has imported load as resources; a new map's image, just copied in by
    /// the editor, isn't imported until the Godot editor next opens the project, so it is read from disk.
    /// </summary>
    public static Texture2D LoadImage(string resPath)
    {
        if (ResourceLoader.Exists(resPath) && GD.Load<Texture2D>(resPath) is { } imported) return imported;
        var image = Image.LoadFromFile(ProjectSettings.GlobalizePath(resPath));
        if (image is null || image.IsEmpty()) throw new MapException($"Can't load map image {resPath}.");
        return ImageTexture.CreateFromImage(image);
    }

    private void AddDemoSetup(Encounter encounter)
    {
        foreach (var (name, file, col, row, speed) in DemoTokens)
            encounter.AddToken(new Token(Ids.New("token"), name, speed, Image: file), new HexCoord(col, row));
        foreach (var token in encounter.Tokens) AddSprite(encounter, token);

        var map = encounter.Map;
        var centre = new HexCoord(12, 12);
        var embers = new List<HexCoord> { centre };
        embers.AddRange(centre.Neighbors());
        string? demon = encounter.Tokens.FirstOrDefault(t => t.Name == "Demon Boss")?.Id;
        map.AddEffect(new AreaEffect(Ids.New("effect"), "Embers", embers, source: demon, remainingRounds: 3));
    }

    /// <summary>Shows a token's picture where it stands, if this identity may see it.</summary>
    private void AddSprite(Encounter encounter, Token token)
    {
        if (!encounter.CanSee(LocalSeat.Identity, token) || token.Image is null) return;
        if (encounter.CellOf(token.Id) is not { } cell) return;
        var sprite = new Sprite2D { Name = token.Id, Texture = GD.Load<Texture2D>(TokenFolder + token.Image) };
        if (sprite.Texture is null) return;
        var layout = encounter.Map.Layout;
        float diameter = (float)layout.HexWidth * 0.92f;
        sprite.Scale = Vector2.One * diameter / sprite.Texture.GetWidth();
        sprite.Position = ToVector(layout.CenterOf(cell));
        _tokens.AddChild(sprite);
    }

    // ---- Zoom and pan -------------------------------------------------------------------------

    private Vector2 MapSize => _map is { ImageWidth: > 0 } m
        ? new Vector2(m.ImageWidth, m.ImageHeight)
        : _background.Texture?.GetSize() ?? new Vector2(1024, 1024);

    public void FitToView()
    {
        var area = GetNode<Control>("Viewport").Size;
        if (area.X < 1 || area.Y < 1) return;
        var size = MapSize;
        float zoom = Mathf.Min(area.X / size.X, area.Y / size.Y);
        _minZoom = zoom * 0.5f;
        SetZoom(zoom);
        _world.Position = (area - size * zoom) / 2;
        _fitted = _map is not null;
    }

    private void SetZoom(float zoom)
    {
        zoom = Mathf.Clamp(zoom, _minZoom, MaxZoom);
        _world.Scale = Vector2.One * zoom;
        _grid.LineWidth = GridLinePixels / zoom;
        _terrain.LineWidth = 3f / zoom;
        _walls.LineWidth = WallPixels / zoom;
        _cursor.LineWidth = OutlinePixels / zoom;
        _selection.LineWidth = OutlinePixels / zoom;
    }

    private void ZoomAround(Vector2 screenPoint, float factor)
    {
        var before = (screenPoint - _world.Position) / _world.Scale.X;
        SetZoom(_world.Scale.X * factor);
        _world.Position = screenPoint - before * _world.Scale.X;
        KeepInReach();
    }

    private void PanBy(Vector2 screenDelta)
    {
        _world.Position += screenDelta;
        KeepInReach();
    }

    /// <summary>
    /// The map can move until its edge reaches the centre of the view, and no further: the map point under
    /// the view centre always stays on the map.
    /// </summary>
    private void KeepInReach()
    {
        var centre = GetNode<Control>("Viewport").Size / 2;
        float zoom = _world.Scale.X;
        var mapPoint = ((centre - _world.Position) / zoom).Clamp(Vector2.Zero, MapSize);
        _world.Position = centre - mapPoint * zoom;
    }

    /// <summary>True when the screen point is over a cell with no tokens, or off the grid.</summary>
    private bool IsEmptyAt(Vector2 screenPoint)
    {
        if (_map is null) return true;
        var local = (screenPoint - _world.Position) / _world.Scale.X;
        return _map.Layout.CellAt(new PixelPoint(local.X, local.Y)) is not { } cell || _map.InhabitantsOf(cell).Count == 0;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || TypingSomewhere()) return;
        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;
        // The keys move the map itself: W pushes it up the screen, D to the right.
        if (dir != Vector2.Zero) PanBy(dir.Normalized() * KeyPanSpeed * (float)delta);
    }

    /// <summary>While a text box (the log input) has focus, keys type rather than pan.</summary>
    private bool TypingSomewhere() => GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;

    private void OnViewportInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                ZoomAround(wheel.Position, ZoomStep);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                ZoomAround(wheel.Position, 1 / ZoomStep);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle } button:
                // Clicking in the map takes focus off the log input, so WASD pans afterwards.
                if (button.Pressed) GetViewport().GuiReleaseFocus();
                _mouseDragging = button.Pressed && IsEmptyAt(button.Position);
                // A right press released without dragging is a click: in play it deselects.
                if (button.ButtonIndex == MouseButton.Right)
                {
                    if (button.Pressed) _rightPressAt = button.Position;
                    else if (_rightPressAt is not null)
                    {
                        _rightPressAt = null;
                        if (!_editMode) RightClicked?.Invoke();
                    }
                }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                if (left.Pressed) GetViewport().GuiReleaseFocus();
                // Touch screens also send an emulated left button; touches are handled below instead.
                if (_editMode && left.Device != -1)
                {
                    if (left.Pressed) StartStroke(left.Position, left.CtrlPressed);
                    else EndStroke();
                }
                else if (!_editMode)
                {
                    // In play a click selects or moves; a press that turns into a drag (a touch pan) isn't a click.
                    if (left.Pressed) _leftPressAt = left.Position;
                    else if (_leftPressAt is { } at)
                    {
                        _leftPressAt = null;
                        if (at.DistanceTo(left.Position) <= ClickSlop) CellClicked?.Invoke(CellAtScreen(left.Position));
                    }
                }
                break;
            case InputEventMagnifyGesture magnify:
                ZoomAround(magnify.Position, magnify.Factor);
                break;
            case InputEventPanGesture pan:
                PanBy(-pan.Delta * 20);
                break;
            case InputEventMouseMotion motion:
                if (_rightPressAt is { } rightAt && rightAt.DistanceTo(motion.Position) > ClickSlop) _rightPressAt = null;
                if (_mouseDragging || motion.ShiftPressed) PanBy(motion.Relative);
                else if (_painting && motion.Device != -1) PaintAt(motion.Position);
                ShowHover(motion.Position);
                break;
            case InputEventScreenTouch touch:
                OnTouch(touch);
                break;
            case InputEventScreenDrag drag:
                OnTouchDrag(drag);
                break;
        }
    }

    // ---- Touch: one finger on empty map pans; two fingers pinch-zoom and pan with their midpoint ----

    private void OnTouch(InputEventScreenTouch touch)
    {
        if (touch.Pressed) _touches[touch.Index] = touch.Position;
        else _touches.Remove(touch.Index);
        // A lone finger pans only if it went down on empty map (in edit mode it paints instead); with two
        // fingers it's a pinch, which also ends any stroke.
        _touchPanning = !_editMode && _touches.Count == 1 && touch.Pressed && IsEmptyAt(touch.Position);
        if (_editMode && _touches.Count == 1 && touch.Pressed) StartStroke(touch.Position, erase: false);
        else if (_painting && _touches.Count > 1) { _painting = false; _lastPaintCell = null; StrokeCancelled?.Invoke(); }
        else if (_painting && !touch.Pressed) EndStroke();
        AcceptEvent();
    }

    private void OnTouchDrag(InputEventScreenDrag drag)
    {
        if (!_touches.TryGetValue(drag.Index, out var previous)) return;
        if (_touches.Count == 1)
        {
            if (_touchPanning) PanBy(drag.Relative);
            else if (_painting) PaintAt(drag.Position);
        }
        else if (_touches.Count == 2)
        {
            var other = _touches.First(t => t.Key != drag.Index).Value;
            float before = previous.DistanceTo(other), after = drag.Position.DistanceTo(other);
            var midBefore = (previous + other) / 2;
            if (before > 1f) ZoomAround(midBefore, after / before);
            PanBy((drag.Position + other) / 2 - midBefore);
        }
        _touches[drag.Index] = drag.Position;
        AcceptEvent();
    }

    private void ShowHover(Vector2? screenPoint)
    {
        if (_map is null) return;
        HexCoord? cell = null;
        if (screenPoint is { } p)
        {
            var local = (p - _world.Position) / _world.Scale.X;
            cell = _map.Layout.CellAt(new PixelPoint(local.X, local.Y));
        }
        _status.Text = cell is { } c ? Describe(c) : _map.Name;
        _cursor.Show(_map, cell, _editMode ? BrushRadius : 0);
        CellHovered?.Invoke(cell);
    }
}
