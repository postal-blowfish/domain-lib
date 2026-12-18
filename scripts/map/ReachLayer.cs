using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Shows where the selected token can go: one colour for cells within its movement, a second for cells
/// it can reach only with double movement.
/// </summary>
public partial class ReachLayer : Node2D
{
    public static readonly Color MoveTint = new(0.35f, 0.8f, 0.95f, 0.14f);   // pale teal-blue
    public static readonly Color DashTint = new(0.72f, 0.5f, 1f, 0.14f);      // pale violet

    private readonly List<(Vector2[] Hex, Color Color)> _cells = new();

    public void Show(BattleMap? map, Reach? reach)
    {
        _cells.Clear();
        if (map is not null && reach is not null)
            foreach (var cell in reach.Cells.Keys)
                _cells.Add((map.Layout.CornersOf(cell).Select(MapView.ToVector).ToArray(), reach.InMove(cell) ? MoveTint : DashTint));
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var (hex, color) in _cells) DrawColoredPolygon(hex, color);
    }
}
