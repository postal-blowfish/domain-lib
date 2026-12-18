using System;
using System.Collections.Generic;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Shows a map: background image, terrain tint, grid and tokens, all inside one "World" node so zoom and
/// pan move them together. Drag with any mouse button to pan, wheel to zoom around the cursor.
/// The map data itself (states, inhabitants, effects) lives in <see cref="BattleMap"/>.
/// </summary>
public partial class MapView : Control
{
    private const string MapPath = "res://data/maps/arena_floor.map.json";
    private const string TokenFolder = "res://data/tokens/";
    private const float MaxZoom = 4f;
    private const float ZoomStep = 1.15f;
    private const float GridLinePixels = 1.5f;

    // Demo setup until there is a scenario file: who stands where, and one area effect.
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
    private bool _dragging;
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
        _status = GetNode<Label>("Bar/Status");

        GetNode<Button>("Bar/Fit").Pressed += FitToView;
        GetNode<CheckBox>("Bar/ShowGrid").Toggled += on => _grid.Visible = on;
        GetNode<CheckBox>("Bar/ShowTerrain").Toggled += on => _terrain.Visible = on;
        var viewport = GetNode<Control>("Viewport");
        viewport.GuiInput += OnViewportInput;
        viewport.Resized += () => { if (!_fitted) FitToView(); };
        viewport.MouseExited += () => ShowHover(null);

        try
        {
            LoadMap();
        }
        catch (Exception e) when (e is MapException or InvalidOperationException)
        {
            _status.Text = e.Message;
        }
    }

    private void LoadMap()
    {
        string json = FileAccess.GetFileAsString(MapPath);
        if (FileAccess.GetOpenError() != Error.Ok)
            throw new MapException($"Can't read {MapPath}: {FileAccess.GetOpenError()}.");
        var map = BattleMap.Load(json);

        if (map.Image is { } image)
        {
            string folder = MapPath[..(MapPath.LastIndexOf('/') + 1)];
            _background.Texture = GD.Load<Texture2D>(folder + image)
                ?? throw new MapException($"Can't load map image {folder + image}.");
        }
        _terrain.SetMap(map);
        _grid.SetLayout(map.Layout);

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

        _map = map;
        _status.Text = map.Name;
        FitToView();
    }

    // ---- Zoom and pan -------------------------------------------------------------------------

    private Vector2 MapSize => _map is { ImageWidth: > 0 } m
        ? new Vector2(m.ImageWidth, m.ImageHeight)
        : _background.Texture?.GetSize() ?? new Vector2(1024, 1024);

    private void FitToView()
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
    }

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
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle } button:
                _dragging = button.Pressed;
                break;
            case InputEventMagnifyGesture magnify:
                ZoomAround(magnify.Position, magnify.Factor);
                break;
            case InputEventPanGesture pan:
                _world.Position -= pan.Delta * 20;
                break;
            case InputEventMouseMotion motion:
                if (_dragging) _world.Position += motion.Relative;
                ShowHover(motion.Position);
                break;
        }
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
