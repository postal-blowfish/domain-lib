using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Walls: a thicker line on every cell edge between impassable ground and ground that can be entered
/// (<see cref="BattleMap.WallEdges"/>), so walls read clearly. Drawn above the grid, which stays thin.
/// Shown and hidden with the terrain overlays.
/// </summary>
public partial class WallLayer : Node2D
{
    public static readonly Color WallColor = new(0.9f, 0.9f, 0.93f, 0.85f);

    private Vector2[] _segments = [];
    private float _lineWidth = 3f;

    public void SetMap(BattleMap map)
    {
        _segments = map.WallEdges().SelectMany(e => new[] { MapView.ToVector(e.A), MapView.ToVector(e.B) }).ToArray();
        QueueRedraw();
    }

    /// <summary>Line width in map pixels; the view sets it from the zoom.</summary>
    public float LineWidth
    {
        get => _lineWidth;
        set { _lineWidth = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (_segments.Length > 0) DrawMultiline(_segments, WallColor, _lineWidth, antialiased: true);
    }
}
