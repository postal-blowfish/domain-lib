using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Map;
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
/// The left button is kept free for tokens. The map isn't held to the screen edges: any point of it, edges
/// included, can be brought to the centre of the view, but no further, so the map can't be lost.
/// The map data itself (states, inhabitants, effects) lives in <see cref="BattleMap"/>.
/// </summary>
public partial class MapView : Control
{
    public const string DefaultMapPath = "res://data/maps/arena_floor.map.json";
    private const string TokenFolder = "res://data/tokens/";
    private const float MaxZoom = 4f;
    private const float ZoomStep = 1.15f;
    private const float GridLinePixels = 1.5f;
    private const float KeyPanSpeed = 700f;   // screen pixels per second

    // Demo setup for the arena until there is a scenario file: who stands where, and one area effect.
    private static readonly (string Id, string Image, int Col, int Row)[] DemoTokens =
    [
        ("knight", "token_knight.png", 11, 20),
        ("cleric", "token_cleric.png", 12, 21),
        ("mage", "token_mage.png", 13, 20),
        ("rogue", "token_rogue.png", 9, 18),
        ("beast", "token_beast.png", 17, 9),
        ("demon_boss", "token_demon_boss.png", 12, 8),
    ];

    private Node2D _world = null!;
    private Sprite2D _background = null!;
    private TerrainLayer _terrain = null!;
    private HexGridLayer _grid = null!;
    private Node2D _tokens = null!;
    private Label _status = null!;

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
        _grid = GetNode<HexGridLayer>("Viewport/World/Grid");
        _tokens = GetNode<Node2D>("Viewport/World/Tokens");
        _status = GetNode<Label>("Viewport/Status");

        var viewport = GetNode<Control>("Viewport");
        viewport.GuiInput += OnViewportInput;
        viewport.Resized += () => { if (!_fitted) FitToView(); };
        viewport.MouseExited += () => ShowHover(null);

        LoadMap(DefaultMapPath);
    }

    // ---- Public controls (used by the menu bar) -----------------------------------------------

    /// <summary>The res:// path of the map on screen, or null when none loaded.</summary>
    public string? CurrentPath { get; private set; }

    public bool GridVisible { get => _grid.Visible; set => _grid.Visible = value; }
    public bool TerrainVisible { get => _terrain.Visible; set => _terrain.Visible = value; }

    /// <summary>Map files (res:// paths) in the maps folder, sorted by name.</summary>
    public static List<string> AvailableMaps()
    {
        var folder = DefaultMapPath[..(DefaultMapPath.LastIndexOf('/') + 1)];
        return DirAccess.GetFilesAt(folder)
            .Where(f => f.EndsWith(".map.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .Select(f => folder + f)
            .ToList();
    }

    /// <summary>Loads a map file and shows it. On failure the current map stays and the reason is returned.</summary>
    public string? LoadMap(string path)
    {
        try
        {
            Show(path, ReadMap(path));
            return null;
        }
        catch (Exception e) when (e is MapException or InvalidOperationException)
        {
            _status.Text = e.Message;
            return e.Message;
        }
    }

    private static BattleMap ReadMap(string path)
    {
        string json = FileAccess.GetFileAsString(path);
        if (FileAccess.GetOpenError() != Error.Ok)
            throw new MapException($"Can't read {path}: {FileAccess.GetOpenError()}.");
        return BattleMap.Load(json);
    }

    private void Show(string path, BattleMap map)
    {
        Texture2D? texture = null;
        if (map.Image is { } image)
        {
            string folder = path[..(path.LastIndexOf('/') + 1)];
            texture = GD.Load<Texture2D>(folder + image)
                ?? throw new MapException($"Can't load map image {folder + image}.");
        }
        _background.Texture = texture;
        _terrain.SetMap(map);
        _grid.SetLayout(map.Layout);
        foreach (var child in _tokens.GetChildren()) child.QueueFree();

        if (path == DefaultMapPath) AddDemoSetup(map);

        _map = map;
        CurrentPath = path;
        _status.Text = map.Name;
        _fitted = false;
        FitToView();
    }

    private void AddDemoSetup(BattleMap map)
    {
        foreach (var (id, file, col, row) in DemoTokens)
        {
            map.Place(id, new HexCoord(col, row));
            var sprite = new Sprite2D { Name = id, Texture = GD.Load<Texture2D>(TokenFolder + file) };
            if (sprite.Texture is null) continue;
            float diameter = (float)map.Layout.HexWidth * 0.92f;
            sprite.Scale = Vector2.One * diameter / sprite.Texture.GetWidth();
            sprite.Position = ToVector(map.Layout.CenterOf(new HexCoord(col, row)));
            _tokens.AddChild(sprite);
        }
        var centre = new HexCoord(12, 12);
        var embers = new List<HexCoord> { centre };
        embers.AddRange(centre.Neighbors());
        map.AddEffect(new AreaEffect("embers", "Embers", embers, source: "demon_boss", remainingRounds: 3));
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
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X += 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X -= 1;
        // The keys move the view, so the map slides the other way.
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
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                GetViewport().GuiReleaseFocus();
                break;
            case InputEventMagnifyGesture magnify:
                ZoomAround(magnify.Position, magnify.Factor);
                break;
            case InputEventPanGesture pan:
                PanBy(-pan.Delta * 20);
                break;
            case InputEventMouseMotion motion:
                if (_mouseDragging || motion.ShiftPressed) PanBy(motion.Relative);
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
        // A lone finger pans only if it went down on empty map; with two fingers it's a pinch.
        _touchPanning = _touches.Count == 1 && touch.Pressed && IsEmptyAt(touch.Position);
        AcceptEvent();
    }

    private void OnTouchDrag(InputEventScreenDrag drag)
    {
        if (!_touches.TryGetValue(drag.Index, out var previous)) return;
        if (_touches.Count == 1)
        {
            if (_touchPanning) PanBy(drag.Relative);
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
        _status.Text = cell is { } c ? _map.Describe(c) : _map.Name;
    }
}
