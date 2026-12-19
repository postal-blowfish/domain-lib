using System;
using System.Collections.Generic;

namespace Domain.Map;

/// <summary>
/// A cell on a pointy-top hex grid in offset coordinates, with odd rows shifted right by half a hex
/// (the layout the map files use). Distance and neighbours go through axial coordinates.
/// </summary>
public readonly record struct HexCoord(int Col, int Row)
{
    // Neighbour offsets differ between even and odd rows in an odd-r layout: E, NE, NW, W, SW, SE.
    private static readonly (int dc, int dr)[] EvenRowSteps = [(1, 0), (0, -1), (-1, -1), (-1, 0), (-1, 1), (0, 1)];
    private static readonly (int dc, int dr)[] OddRowSteps = [(1, 0), (1, -1), (0, -1), (-1, 0), (0, 1), (1, 1)];

    /// <summary>Axial q (column skewed by row).</summary>
    public int Q => Col - (Row - (Row & 1)) / 2;

    public static HexCoord FromAxial(int q, int r) => new(q + (r - (r & 1)) / 2, r);

    /// <summary>The six adjacent cells, whether or not they are on a map.</summary>
    public IEnumerable<HexCoord> Neighbors()
    {
        var steps = (Row & 1) == 0 ? EvenRowSteps : OddRowSteps;
        foreach (var (dc, dr) in steps)
            yield return new HexCoord(Col + dc, Row + dr);
    }

    /// <summary>
    /// This cell and every cell within <paramref name="radius"/> steps of it, whether or not they are on a
    /// map: radius 0 is the cell alone, radius 1 adds its six neighbours (7 cells).
    /// </summary>
    public IEnumerable<HexCoord> Disc(int radius)
    {
        if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius), "Radius can't be negative.");
        for (int dr = -radius; dr <= radius; dr++)
            for (int dq = Math.Max(-radius, -dr - radius); dq <= Math.Min(radius, -dr + radius); dq++)
                yield return FromAxial(Q + dq, Row + dr);
    }

    /// <summary>Number of cell steps between two cells.</summary>
    public int DistanceTo(HexCoord other)
    {
        int dq = Q - other.Q, dr = Row - other.Row;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>Rounds fractional axial coordinates to the nearest cell (cube rounding).</summary>
    public static HexCoord RoundAxial(double q, double r)
    {
        double s = -q - r;
        double rq = Math.Round(q), rr = Math.Round(r), rs = Math.Round(s);
        double dq = Math.Abs(rq - q), dr = Math.Abs(rr - r), ds = Math.Abs(rs - s);
        if (dq > dr && dq > ds) rq = -rr - rs;
        else if (dr > ds) rr = -rq - rs;
        return FromAxial((int)rq, (int)rr);
    }

    /// <summary>
    /// The cells on a straight line from this cell to another, both ends included, each one step from the
    /// last. Used to fill in the cells a fast paint stroke skips between two mouse positions.
    /// </summary>
    public IEnumerable<HexCoord> LineTo(HexCoord other)
    {
        int n = DistanceTo(other);
        // A tiny nudge keeps points that land exactly on an edge from flipping between cells.
        double aq = Q + 1e-6, ar = Row + 2e-6, bq = other.Q + 1e-6, br = other.Row + 2e-6;
        for (int i = 0; i <= n; i++)
        {
            double t = n == 0 ? 0 : (double)i / n;
            yield return RoundAxial(aq + (bq - aq) * t, ar + (br - ar) * t);
        }
    }

    public override string ToString() => $"{Col},{Row}";
}
