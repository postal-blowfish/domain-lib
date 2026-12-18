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

    /// <summary>Number of cell steps between two cells.</summary>
    public int DistanceTo(HexCoord other)
    {
        int dq = Q - other.Q, dr = Row - other.Row;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    public override string ToString() => $"{Col},{Row}";
}
