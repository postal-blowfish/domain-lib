using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>A subtle highlight on the cell under the cursor.</summary>
public partial class CursorLayer : Node2D
{
    private static readonly Color Fill = new(1f, 1f, 1f, 0.10f);
    private static readonly Color Edge = new(1f, 1f, 1f, 0.45f);

    private Vector2[]? _hex;
    private float _lineWidth = 1.5f;

    public void Show(BattleMap? map, HexCoord? cell)
    {
        _hex = map is not null && cell is { } c ? map.Layout.CornersOf(c).Select(MapView.ToVector).ToArray() : null;
        QueueRedraw();
    }

    public float LineWidth
    {
        get => _lineWidth;
        set { _lineWidth = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (_hex is null) return;
        DrawColoredPolygon(_hex, Fill);
        DrawPolyline([.. _hex, _hex[0]], Edge, _lineWidth);
    }
}
