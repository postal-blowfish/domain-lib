using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>Draws every grid edge once. The colour comes from the invert shader on this node's material.</summary>
public partial class HexGridLayer : Node2D
{
    private Vector2[] _segments = [];
    private float _width = 1.5f;

    public void SetLayout(HexLayout layout)
    {
        _segments = layout.GridEdges()
            .SelectMany(e => new[] { MapView.ToVector(e.A), MapView.ToVector(e.B) })
            .ToArray();
        QueueRedraw();
    }

    /// <summary>Line width in map pixels; the view sets it from the zoom so lines stay the same on screen.</summary>
    public float LineWidth
    {
        get => _width;
        set { _width = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (_segments.Length > 0)
            DrawMultiline(_segments, Colors.White, _width);
    }
}
