using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Cell overlays: brown-orange on challenging cells, gray on impassable ones, nothing on clear. In the
/// editor it also outlines borderline cells (close to the auto-read threshold) for a human to decide.
/// </summary>
public partial class TerrainLayer : Node2D
{
    public static readonly Color ChallengingTint = new(0.80f, 0.45f, 0.12f, 0.38f);
    public static readonly Color ImpassableTint = new(0.42f, 0.42f, 0.46f, 0.62f);
    public static readonly Color BorderlineColor = new(1f, 0.86f, 0.25f, 0.95f);

    private readonly List<(Vector2[] Hex, Color Color)> _fills = new();
    private readonly List<Vector2[]> _borderline = new();
    private float _lineWidth = 2f;

    public void SetMap(BattleMap map, IReadOnlyCollection<HexCoord>? borderline = null)
    {
        _fills.Clear();
        _borderline.Clear();
        foreach (var cell in map.Layout.AllCells())
        {
            var state = map.StateOf(cell);
            if (state == CellState.Clear) continue;
            _fills.Add((Corners(map, cell), state == CellState.Challenging ? ChallengingTint : ImpassableTint));
        }
        foreach (var cell in borderline ?? [])
        {
            var hex = Corners(map, cell);
            _borderline.Add([.. hex, hex[0]]);
        }
        QueueRedraw();
    }

    /// <summary>Outline width in map pixels; the view sets it from the zoom.</summary>
    public float LineWidth
    {
        get => _lineWidth;
        set { _lineWidth = value; if (_borderline.Count > 0) QueueRedraw(); }
    }

    private static Vector2[] Corners(BattleMap map, HexCoord cell) =>
        map.Layout.CornersOf(cell).Select(MapView.ToVector).ToArray();

    public override void _Draw()
    {
        foreach (var (hex, color) in _fills)
            DrawColoredPolygon(hex, color);
        foreach (var outline in _borderline)
            DrawPolyline(outline, BorderlineColor, _lineWidth);
    }
}
