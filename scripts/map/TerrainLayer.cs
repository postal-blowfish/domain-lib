using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>Tints challenging cells with a translucent brown-orange.</summary>
public partial class TerrainLayer : Node2D
{
    public static readonly Color ChallengingTint = new(0.80f, 0.45f, 0.12f, 0.35f);

    private readonly List<Vector2[]> _challenging = new();

    public void SetMap(BattleMap map)
    {
        _challenging.Clear();
        foreach (var cell in map.CellsWithState(CellState.Challenging))
            _challenging.Add(map.Layout.CornersOf(cell).Select(MapView.ToVector).ToArray());
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var hex in _challenging)
            DrawColoredPolygon(hex, ChallengingTint);
    }
}
