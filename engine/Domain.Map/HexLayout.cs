using System;
using System.Collections.Generic;

namespace Domain.Map;

/// <summary>A point in map image pixels. Kept separate from Godot's Vector2 so the engine stays Godot-free.</summary>
public readonly record struct PixelPoint(double X, double Y);

/// <summary>
/// Geometry of a pointy-top, odd-rows-right hex grid laid over a map image: where each cell sits in image
/// pixels, which cell a pixel falls in, and the line segments that draw the grid.
/// </summary>
public sealed class HexLayout
{
    private static readonly double Sqrt3 = Math.Sqrt(3);

    /// <param name="size">Corner-to-centre radius in image pixels.</param>
    /// <param name="origin">Image pixel position of the centre of cell 0,0.</param>
    public HexLayout(double size, PixelPoint origin, int columns, int rows)
    {
        if (size <= 0) throw new MapException("Hex size must be above 0.");
        if (columns <= 0 || rows <= 0) throw new MapException("The grid needs at least one column and one row.");
        Size = size;
        Origin = origin;
        Columns = columns;
        Rows = rows;
    }

    public double Size { get; }
    public PixelPoint Origin { get; }
    public int Columns { get; }
    public int Rows { get; }

    /// <summary>Width of one hex (flat side to flat side).</summary>
    public double HexWidth => Sqrt3 * Size;
    /// <summary>Distance between row centres.</summary>
    public double RowSpacing => 1.5 * Size;

    public bool Contains(HexCoord cell) =>
        cell.Col >= 0 && cell.Col < Columns && cell.Row >= 0 && cell.Row < Rows;

    public IEnumerable<HexCoord> AllCells()
    {
        for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++)
                yield return new HexCoord(col, row);
    }

    public PixelPoint CenterOf(HexCoord cell)
    {
        double shift = (cell.Row & 1) == 1 ? HexWidth / 2 : 0;
        return new PixelPoint(Origin.X + cell.Col * HexWidth + shift, Origin.Y + cell.Row * RowSpacing);
    }

    /// <summary>The six corners, clockwise from the top point.</summary>
    public PixelPoint[] CornersOf(HexCoord cell)
    {
        var c = CenterOf(cell);
        var corners = new PixelPoint[6];
        for (int i = 0; i < 6; i++)
        {
            double angle = Math.PI / 180 * (60 * i - 90);
            corners[i] = new PixelPoint(c.X + Size * Math.Cos(angle), c.Y + Size * Math.Sin(angle));
        }
        return corners;
    }

    /// <summary>The cell a pixel falls in, or null when it is off the grid.</summary>
    public HexCoord? CellAt(PixelPoint p)
    {
        double x = (p.X - Origin.X) / Size, y = (p.Y - Origin.Y) / Size;
        double q = Sqrt3 / 3 * x - y / 3, r = 2.0 / 3 * y;
        var cell = HexCoord.FromAxial(CubeRound(q, r, out int rr), rr);
        return Contains(cell) ? cell : null;
    }

    private static int CubeRound(double q, double r, out int roundedR)
    {
        double s = -q - r;
        double rq = Math.Round(q), rr = Math.Round(r), rs = Math.Round(s);
        double dq = Math.Abs(rq - q), dr = Math.Abs(rr - r), ds = Math.Abs(rs - s);
        if (dq > dr && dq > ds) rq = -rr - rs;
        else if (dr > ds) rr = -rq - rs;
        roundedR = (int)rr;
        return (int)rq;
    }

    /// <summary>
    /// Every edge of every cell, each shared edge once, as pairs of points. Drawing each edge once keeps a
    /// translucent grid even (overlapping lines would show darker).
    /// </summary>
    public List<(PixelPoint A, PixelPoint B)> GridEdges()
    {
        var seen = new HashSet<(long, long, long, long)>();
        var edges = new List<(PixelPoint, PixelPoint)>();
        foreach (var cell in AllCells())
        {
            var corners = CornersOf(cell);
            for (int i = 0; i < 6; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % 6];
                var ka = Key(a);
                var kb = Key(b);
                var key = ka.CompareTo(kb) <= 0 ? (ka.Item1, ka.Item2, kb.Item1, kb.Item2) : (kb.Item1, kb.Item2, ka.Item1, ka.Item2);
                if (seen.Add(key)) edges.Add((a, b));
            }
        }
        return edges;
    }

    // Corners shared by neighbouring cells come out of the trig with tiny differences; round before comparing.
    private static (long, long) Key(PixelPoint p) => ((long)Math.Round(p.X * 100), (long)Math.Round(p.Y * 100));
}
