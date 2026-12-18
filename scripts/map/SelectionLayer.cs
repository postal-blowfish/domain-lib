using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>
/// Drawn above the tokens: thin corner brackets around the selected token (a light bounding box), and the
/// path the token would take to the cell under the cursor.
/// </summary>
public partial class SelectionLayer : Node2D
{
    private static readonly Color BracketColor = new(1f, 0.95f, 0.8f, 0.75f);
    /// <summary>Guideline colours: within movement, within double movement, out of reach.</summary>
    public static readonly Color InMoveColor = new(0.35f, 0.95f, 0.45f, 0.95f);
    public static readonly Color InDashColor = new(1f, 0.85f, 0.2f, 0.95f);
    public static readonly Color OutOfReachColor = new(1f, 0.32f, 0.3f, 0.95f);

    private Rect2? _box;
    private Vector2[] _path = [];
    private Color _pathColor = InMoveColor;
    private float _lineWidth = 1.5f;

    public void ShowSelection(BattleMap? map, HexCoord? cell, Vector2? centre = null)
    {
        _box = null;
        if (map is not null && cell is { } c)
        {
            var at = centre ?? MapView.ToVector(map.Layout.CenterOf(c));
            float half = (float)map.Layout.HexWidth * 0.5f;
            _box = new Rect2(at - new Vector2(half, half), new Vector2(half, half) * 2);
        }
        QueueRedraw();
    }

    /// <summary>A thin guideline from the token through the centres of the path's cells, in the given colour.</summary>
    public void ShowPath(BattleMap? map, HexCoord? from, IReadOnlyList<HexCoord>? path, Color? color = null)
    {
        _path = map is not null && from is { } f && path is { Count: > 0 }
            ? new[] { f }.Concat(path).Select(c => MapView.ToVector(map.Layout.CenterOf(c))).ToArray()
            : [];
        _pathColor = color ?? InMoveColor;
        QueueRedraw();
    }

    public float LineWidth
    {
        get => _lineWidth;
        set { _lineWidth = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (_path.Length > 1)
        {
            DrawPolyline(_path, _pathColor, _lineWidth, true);
            DrawCircle(_path[^1], _lineWidth * 2.5f, _pathColor);
        }
        if (_box is not { } box) return;
        // Corner brackets only: enough to frame the token without boxing it in.
        float arm = box.Size.X * 0.22f;
        var corners = new[] { box.Position, box.Position + new Vector2(box.Size.X, 0), box.End, box.Position + new Vector2(0, box.Size.Y) };
        var dirs = new[] { (new Vector2(1, 0), new Vector2(0, 1)), (new Vector2(-1, 0), new Vector2(0, 1)), (new Vector2(-1, 0), new Vector2(0, -1)), (new Vector2(1, 0), new Vector2(0, -1)) };
        for (int i = 0; i < 4; i++)
        {
            DrawLine(corners[i], corners[i] + dirs[i].Item1 * arm, BracketColor, _lineWidth, true);
            DrawLine(corners[i], corners[i] + dirs[i].Item2 * arm, BracketColor, _lineWidth, true);
        }
    }
}
