using Domain.Map;

namespace Domain.Map.Tests;

public class HexGeometryTests
{
    private static readonly HexLayout Layout = new(48, new PixelPoint(26.339, 16), 25, 29);

    [Fact]
    public void Centres_follow_odd_rows_shifted_right()
    {
        double w = Math.Sqrt(3) * 48;
        Assert.Equal(new PixelPoint(26.339, 16), Layout.CenterOf(new(0, 0)));
        var oddRow = Layout.CenterOf(new(0, 1));
        Assert.Equal(26.339 + w / 2, oddRow.X, 6);
        Assert.Equal(16 + 72, oddRow.Y, 6);
        var c = Layout.CenterOf(new(3, 2));
        Assert.Equal(26.339 + 3 * w, c.X, 6);
        Assert.Equal(16 + 144, c.Y, 6);
    }

    [Fact]
    public void Every_cell_centre_maps_back_to_itself()
    {
        foreach (var cell in Layout.AllCells())
            Assert.Equal(cell, Layout.CellAt(Layout.CenterOf(cell)));
    }

    [Fact]
    public void Points_near_a_centre_stay_in_that_cell()
    {
        var cell = new HexCoord(7, 9);
        var c = Layout.CenterOf(cell);
        // Inside the inscribed circle (radius = sqrt(3)/2 * size) in every direction.
        double reach = Math.Sqrt(3) / 2 * 48 - 0.5;
        for (int deg = 0; deg < 360; deg += 15)
        {
            double a = deg * Math.PI / 180;
            Assert.Equal(cell, Layout.CellAt(new PixelPoint(c.X + reach * Math.Cos(a), c.Y + reach * Math.Sin(a))));
        }
    }

    [Fact]
    public void Crossing_a_shared_edge_reaches_the_neighbour()
    {
        foreach (var start in new[] { new HexCoord(5, 4), new HexCoord(5, 5) })
        {
            var c = Layout.CenterOf(start);
            foreach (var n in start.Neighbors())
            {
                var nc = Layout.CenterOf(n);
                // 60% of the way to the neighbour's centre is past the shared edge.
                var p = new PixelPoint(c.X + 0.6 * (nc.X - c.X), c.Y + 0.6 * (nc.Y - c.Y));
                Assert.Equal(n, Layout.CellAt(p));
            }
        }
    }

    [Fact]
    public void Off_grid_points_have_no_cell()
    {
        Assert.Null(Layout.CellAt(new PixelPoint(-100, -100)));
        Assert.Null(Layout.CellAt(new PixelPoint(5000, 100)));
    }

    [Fact]
    public void Neighbours_are_six_cells_one_step_away()
    {
        foreach (var cell in new[] { new HexCoord(4, 4), new HexCoord(4, 5) })
        {
            var ns = cell.Neighbors().ToList();
            Assert.Equal(6, ns.Distinct().Count());
            Assert.All(ns, n => Assert.Equal(1, cell.DistanceTo(n)));
            // Neighbouring centres are exactly one hex width apart.
            Assert.All(ns, n =>
            {
                var a = Layout.CenterOf(cell); var b = Layout.CenterOf(n);
                Assert.Equal(Math.Sqrt(3) * 48, Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)), 6);
            });
        }
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0)]
    [InlineData(0, 0, 3, 0, 3)]
    [InlineData(0, 0, 0, 2, 2)]
    [InlineData(0, 0, 1, 2, 2)]
    [InlineData(0, 0, 2, 2, 3)]
    [InlineData(2, 1, 2, 3, 2)]
    [InlineData(0, 0, 0, 4, 4)]
    [InlineData(5, 5, 1, 1, 6)]
    public void Distance_counts_cell_steps(int c1, int r1, int c2, int r2, int expected)
    {
        Assert.Equal(expected, new HexCoord(c1, r1).DistanceTo(new HexCoord(c2, r2)));
        Assert.Equal(expected, new HexCoord(c2, r2).DistanceTo(new HexCoord(c1, r1)));
    }

    [Fact]
    public void Grid_edges_are_each_drawn_once()
    {
        // A single hex has 6 edges; two side-by-side hexes share one.
        Assert.Equal(6, new HexLayout(10, new PixelPoint(0, 0), 1, 1).GridEdges().Count);
        Assert.Equal(11, new HexLayout(10, new PixelPoint(0, 0), 2, 1).GridEdges().Count);
        // Each edge sits between a cell and one of its six neighbour slots; inner edges are shared by two
        // cells, outline edges (neighbour slot off the grid) belong to one.
        int cells = Layout.Columns * Layout.Rows;
        int outline = Layout.AllCells().Sum(c => c.Neighbors().Count(n => !Layout.Contains(n)));
        Assert.Equal((6 * cells + outline) / 2, Layout.GridEdges().Count);
    }
}
