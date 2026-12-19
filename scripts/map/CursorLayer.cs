using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>A subtle highlight on the cell under the cursor (or, when editing, every cell the brush covers).</summary>
public partial class CursorLayer : Node2D
{
    private static readonly Color Fill = new(1f, 1f, 1f, 0.10f);
    private static readonly Color Edge = new(1f, 1f, 1f, 0.45f);

    private Vector2[][] _hexes = [];
    private float _lineWidth = 1.5f;

    public void Show(BattleMap? map, HexCoord? cell, int radius = 0)
    {
        _hexes = map is not null && cell is { } c
            ? c.Disc(radius).Where(map.Layout.Contains).Select(h => map.Layout.CornersOf(h).Select(MapView.ToVector).ToArray()).ToArray()
            : [];
        QueueRedraw();
    }

    public float LineWidth
    {
        get => _lineWidth;
        set { _lineWidth = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        foreach (var hex in _hexes)
        {
            DrawColoredPolygon(hex, Fill);
            DrawPolyline([.. hex, hex[0]], Edge, _lineWidth);
        }
    }
}
