using Domain.Map;

namespace Domain.Map.Tests;

public class MovementTests
{
    /// <summary>A plain 10x5 map; cells listed in the arguments get the given state.</summary>
    private static BattleMap Strip(params (int col, int row, CellState state)[] cells)
    {
        var map = new BattleMap("strip", new HexLayout(10, new PixelPoint(10, 10), 10, 5));
        foreach (var (c, r, s) in cells) map.SetState(new HexCoord(c, r), s);
        return map;
    }

    private static (BattleMap map, MovementTracker moves) Setup(int speed, params (int col, int row, CellState state)[] cells)
    {
        var map = Strip(cells);
        map.Place("hero", new HexCoord(0, 2));
        var moves = new MovementTracker();
        moves.Register("hero", speed);
        return (map, moves);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void Challenging_cells_alternate_between_two_and_one(int before, int expected) =>
        Assert.Equal(expected, MovementTracker.EntryCost(CellState.Challenging, before));

    [Fact]
    public void Clear_costs_one_and_impassable_blocks()
    {
        Assert.Equal(1, MovementTracker.EntryCost(CellState.Clear, 0));
        Assert.Null(MovementTracker.EntryCost(CellState.Impassable, 0));
    }

    [Fact]
    public void Clear_ground_reach_is_the_movement_value_and_double_for_the_dash_band()
    {
        var (map, moves) = Setup(3);
        var reach = moves.ReachOf(map, "hero");
        Assert.Equal((3, 6), (reach.MoveBudget, reach.DashBudget));
        Assert.True(reach.InMove(new(3, 2)));
        Assert.False(reach.InDash(new(3, 2)));
        Assert.True(reach.InDash(new(4, 2)));
        Assert.True(reach.InDash(new(6, 2)));
        Assert.False(reach.Cells.ContainsKey(new(7, 2)));
        Assert.False(reach.Cells.ContainsKey(new(0, 2)));   // its own cell isn't a destination
        Assert.All(reach.Cells.Values, c => Assert.Equal(new HexCoord(0, 2).DistanceTo(c.Cell), c.Cost));
    }

    [Fact]
    public void A_row_of_challenging_cells_costs_two_one_two_one()
    {
        // Row 2, columns 1..4 challenging: costs 2,1,2,1 => totals 2,3,5,6.
        var (map, moves) = Setup(10,
            (1, 2, CellState.Challenging), (2, 2, CellState.Challenging), (3, 2, CellState.Challenging), (4, 2, CellState.Challenging),
            // Wall off the rows above and below so the only way along is through the challenging cells.
            (1, 1, CellState.Impassable), (2, 1, CellState.Impassable), (3, 1, CellState.Impassable), (4, 1, CellState.Impassable), (0, 1, CellState.Impassable),
            (1, 3, CellState.Impassable), (2, 3, CellState.Impassable), (3, 3, CellState.Impassable), (4, 3, CellState.Impassable), (0, 3, CellState.Impassable));
        var reach = moves.ReachOf(map, "hero");
        Assert.Equal(2, reach.Cells[new(1, 2)].Cost);
        Assert.Equal(3, reach.Cells[new(2, 2)].Cost);
        Assert.Equal(5, reach.Cells[new(3, 2)].Cost);
        Assert.Equal(6, reach.Cells[new(4, 2)].Cost);
        Assert.Equal(4, reach.Cells[new(4, 2)].ChallengingEntered);
        Assert.Equal([new(1, 2), new(2, 2), new(3, 2), new(4, 2)], reach.Cells[new(4, 2)].Path);
    }

    [Fact]
    public void The_cheapest_way_wins_when_going_around_saves_movement()
    {
        // Three challenging cells straight ahead: through them to 4,2 costs 2 + 1 + 2 + 1 = 6. Stepping up a
        // row and back down avoids them for 5, so the search goes around.
        var (map, moves) = Setup(10, (1, 2, CellState.Challenging), (2, 2, CellState.Challenging), (3, 2, CellState.Challenging));
        var cell = moves.ReachOf(map, "hero").Cells[new(4, 2)];
        Assert.Equal(5, cell.Cost);
        Assert.Equal(0, cell.ChallengingEntered);
        Assert.All(cell.Path, c => Assert.NotEqual(CellState.Challenging, map.StateOf(c)));
    }

    [Fact]
    public void Impassable_cells_and_other_tokens_block_the_way()
    {
        // A wall down column 2 with no gap: nothing past it is reachable.
        var wall = Enumerable.Range(0, 5).Select(r => (2, r, CellState.Impassable)).ToArray();
        var (map, moves) = Setup(10, wall);
        var reach = moves.ReachOf(map, "hero");
        Assert.DoesNotContain(reach.Cells.Keys, c => c.Col >= 2 && c.Row == 2);
        Assert.False(reach.Cells.ContainsKey(new(2, 2)));

        // Open a gap at 2,4 but stand another token in it.
        map.SetState(new HexCoord(2, 4), CellState.Clear);
        map.Place("guard", new HexCoord(2, 4));
        moves.Register("guard", 5);
        reach = moves.ReachOf(map, "hero");
        Assert.False(reach.Cells.ContainsKey(new(2, 4)));
        Assert.False(reach.Cells.ContainsKey(new(3, 2)));
        map.Remove("guard");
        reach = moves.ReachOf(map, "hero");
        Assert.True(reach.Cells.ContainsKey(new(3, 2)));
    }

    [Fact]
    public void Moving_spends_movement_and_carries_the_challenging_count_through_the_turn()
    {
        var (map, moves) = Setup(4, (1, 2, CellState.Challenging), (3, 2, CellState.Challenging));
        var step = moves.Move(map, "hero", new(1, 2));      // 1st challenging: 2
        Assert.Equal(2, step.Cost);
        Assert.Equal(new HexCoord(1, 2), map.CellOf("hero"));
        Assert.Equal((2, 1), (moves.Spent("hero"), moves.ChallengingEntered("hero")));

        var reach = moves.ReachOf(map, "hero");
        Assert.Equal((2, 6), (reach.MoveBudget, reach.DashBudget));
        // 2,2 clear (1) then 3,2 is the 2nd challenging cell this turn: costs 1, so 2 in all.
        Assert.Equal(2, reach.Cells[new(3, 2)].Cost);
        Assert.True(reach.InMove(new(3, 2)));

        moves.Move(map, "hero", new(3, 2));
        Assert.Equal((4, 2), (moves.Spent("hero"), moves.ChallengingEntered("hero")));
        reach = moves.ReachOf(map, "hero");
        Assert.Equal(0, reach.MoveBudget);
        Assert.All(reach.Cells.Keys, c => Assert.True(reach.InDash(c)));   // only the dash band is left
    }

    [Fact]
    public void A_cell_beyond_double_movement_is_refused_and_nothing_changes()
    {
        var (map, moves) = Setup(2);
        var e = Assert.Throws<MapException>(() => moves.Move(map, "hero", new(5, 2)));
        Assert.Contains("can't reach", e.Message);
        Assert.Equal(new HexCoord(0, 2), map.CellOf("hero"));
        Assert.Equal(0, moves.Spent("hero"));
        moves.Move(map, "hero", new(4, 2));   // exactly double
        Assert.Equal(4, moves.Spent("hero"));
        Assert.Empty(moves.ReachOf(map, "hero").Cells);
    }

    [Fact]
    public void A_new_round_resets_spent_movement_and_the_challenging_count()
    {
        var (map, moves) = Setup(3, (1, 2, CellState.Challenging));
        moves.Move(map, "hero", new(1, 2));
        moves.NewRound();
        Assert.Equal((0, 0), (moves.Spent("hero"), moves.ChallengingEntered("hero")));
        Assert.Equal(3, moves.ReachOf(map, "hero").MoveBudget);
    }

    [Fact]
    public void Paths_are_unbroken_steps_ending_at_the_cell()
    {
        var map = TestData.Arena();
        map.Place("knight", new HexCoord(11, 20));
        var moves = new MovementTracker();
        moves.Register("knight", 5);
        var reach = moves.ReachOf(map, "knight");
        Assert.NotEmpty(reach.Cells);
        foreach (var r in reach.Cells.Values)
        {
            Assert.Equal(r.Cell, r.Path[^1]);
            var prev = new HexCoord(11, 20);
            int cost = 0, count = 0;
            foreach (var c in r.Path)
            {
                Assert.Equal(1, prev.DistanceTo(c));
                Assert.NotEqual(CellState.Impassable, map.StateOf(c));
                cost += MovementTracker.EntryCost(map.StateOf(c), count)!.Value;
                if (map.StateOf(c) == CellState.Challenging) count++;
                prev = c;
            }
            Assert.Equal(r.Cost, cost);   // the path really costs what it says
            Assert.True(r.Cost <= 10);
        }
    }

    [Fact]
    public void Paths_beyond_this_turns_reach_are_still_found_but_walled_off_cells_are_not()
    {
        var wall = Enumerable.Range(0, 5).Select(r => (5, r, CellState.Impassable)).ToArray();
        var (map, moves) = Setup(1, wall);
        var all = moves.PathsFrom(map, "hero");
        Assert.Equal(4, all[new(4, 2)].Cost);                 // well past double movement (2)
        Assert.False(moves.ReachOf(map, "hero").Cells.ContainsKey(new(4, 2)));
        Assert.False(all.ContainsKey(new(6, 2)));              // behind the wall
        Assert.False(all.ContainsKey(new(5, 2)));              // impassable itself
    }

    [Fact]
    public void Unknown_tokens_and_negative_speeds_are_refused()
    {
        var moves = new MovementTracker();
        Assert.Throws<MapException>(() => moves.Register("x", -1));
        Assert.Throws<MapException>(() => moves.Speed("nobody"));
        var map = Strip();
        moves.Register("ghost", 3);
        Assert.Throws<MapException>(() => moves.ReachOf(map, "ghost"));   // not placed
    }
}
