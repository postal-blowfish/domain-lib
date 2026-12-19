using Domain.Map;

namespace Domain.Map.Tests;

public class BrushTests
{
    [Fact]
    public void A_disc_of_radius_one_is_the_cell_and_its_six_neighbours()
    {
        foreach (var centre in new[] { new HexCoord(5, 4), new HexCoord(5, 5) })   // even and odd rows
        {
            var disc = centre.Disc(1).ToHashSet();
            Assert.Equal(7, disc.Count);
            Assert.True(disc.SetEquals(centre.Neighbors().Append(centre)));
            Assert.Equal([centre], centre.Disc(0));
            Assert.Equal(19, centre.Disc(2).Distinct().Count());
            Assert.All(centre.Disc(2), c => Assert.True(centre.DistanceTo(c) <= 2));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexCoord(0, 0).Disc(-1).ToList());
    }

    [Fact]
    public void The_large_brush_paints_seven_cells_as_one_stroke_and_skips_cells_off_the_map()
    {
        var s = new MapEditSession(TestData.Small());
        s.BeginStroke();
        int changed = s.PaintBrush(new HexCoord(1, 1), MapEditSession.LargeBrushRadius, CellState.Impassable);
        s.EndStroke();
        Assert.Equal(6, changed);   // 7 cells, one of them (2,0) already impassable
        Assert.All(new HexCoord(1, 1).Disc(1), c => Assert.Equal(CellState.Impassable, s.Map.StateOf(c)));
        Assert.Equal(1, s.UndoCount);

        // At a corner most of the brush is off the map; only the cells on it are painted.
        s.BeginStroke();
        int corner = s.PaintBrush(new HexCoord(3, 2), MapEditSession.LargeBrushRadius, CellState.Challenging);
        s.EndStroke();
        Assert.Equal(new HexCoord(3, 2).Disc(1).Count(c => s.Map.Layout.Contains(c)), corner);
        Assert.True(s.Undo());
        Assert.Equal(CellState.Impassable, s.Map.StateOf(new HexCoord(2, 1)));
    }
}

public class FillTests
{
    [Fact]
    public void Fill_sets_every_cell_as_one_undoable_step()
    {
        var s = new MapEditSession(TestData.Small());
        int changed = s.Fill(CellState.Impassable);
        Assert.Equal(11, changed);   // 12 cells, one already impassable
        Assert.All(s.Map.Layout.AllCells(), c => Assert.Equal(CellState.Impassable, s.Map.StateOf(c)));
        Assert.True(s.Dirty);
        Assert.True(s.Undo());
        Assert.Equal(CellState.Challenging, s.Map.StateOf(new HexCoord(1, 1)));
        Assert.Equal(CellState.Clear, s.Map.StateOf(new HexCoord(0, 0)));
        Assert.False(s.Dirty);
    }

    [Fact]
    public void Fill_is_a_fresh_start_for_auto_read_and_a_fill_that_changes_nothing_takes_no_undo_step()
    {
        var s = new MapEditSession(TestData.Small());
        s.Paint(new HexCoord(0, 0), CellState.Clear);
        s.EndStroke();
        Assert.NotEmpty(s.HandPainted);
        s.Fill(CellState.Impassable);
        Assert.Empty(s.HandPainted);
        s.Undo();
        Assert.Contains(new HexCoord(0, 0), s.HandPainted);   // undo brings the marks back
        s.Fill(CellState.Clear);
        Assert.Empty(s.HandPainted);
        int steps = s.UndoCount;
        Assert.Equal(0, s.Fill(CellState.Clear));
        Assert.Equal(steps, s.UndoCount);

        // With no undo history kept, a no-op fill must not drop anything either.
        var none = new MapEditSession(TestData.Small(), undoDepth: 0);
        Assert.Equal(2, none.Fill(CellState.Clear));   // the challenging and impassable cells
        Assert.Equal(0, none.Fill(CellState.Clear));
        Assert.Equal(0, none.UndoCount);
        var one = new MapEditSession(TestData.Small(), undoDepth: 1);
        one.Fill(CellState.Impassable);
        Assert.Equal(0, one.Fill(CellState.Impassable));
        Assert.Equal(1, one.UndoCount);              // the first fill is still undoable
        Assert.True(one.Undo());
        Assert.Equal(CellState.Challenging, one.Map.StateOf(new HexCoord(1, 1)));
    }
}

public class MapInfoTests
{
    [Fact]
    public void Name_lore_and_mechanics_survive_a_save_and_load()
    {
        var map = TestData.Small();
        map.Name = "  The Sunken Hall ";
        map.Lore = "Flooded when the dam broke.\nThe statues' eyes still glow.";
        map.Mechanics.Add(new MapMechanic("darkness", "Dim light everywhere"));
        map.Mechanics.Add(new MapMechanic("low_gravity"));
        string json = map.ToJson();
        Assert.Contains("statues' eyes", json);   // readable, not \u0027
        var back = BattleMap.Load(json);
        Assert.Equal("The Sunken Hall", back.Name);
        Assert.Equal(map.Lore, back.Lore);
        Assert.Equal([new MapMechanic("darkness", "Dim light everywhere"), new MapMechanic("low_gravity")], back.Mechanics);
        Assert.Equal(json, back.ToJson());
    }

    [Fact]
    public void Older_files_without_lore_or_mechanics_still_load_and_bad_mechanics_are_refused()
    {
        var arena = TestData.Arena();
        Assert.Equal("", arena.Lore);
        Assert.Empty(arena.Mechanics);
        string bad = TestData.Small().ToJson().Replace("\"mechanics\": []", "\"mechanics\": [{\"note\": \"no id\"}]");
        Assert.Throws<MapException>(() => BattleMap.Load(bad));
        var blank = TestData.Small();
        blank.Name = "   ";
        Assert.Equal("Untitled map", blank.Name);
    }

    [Fact]
    public void Info_edits_are_unsaved_changes_that_undo_does_not_take_back()
    {
        var s = new MapEditSession(TestData.Small());
        Assert.False(s.SetInfo("Small", ""));
        Assert.False(s.Dirty);
        s.Paint(new HexCoord(0, 0), CellState.Impassable);
        s.EndStroke();
        Assert.True(s.SetInfo("Renamed", "Some lore"));
        Assert.True(s.Undo());                         // takes back the paint, not the rename
        Assert.Equal("Renamed", s.Map.Name);
        Assert.Equal("Some lore", s.Map.Lore);
        Assert.True(s.Dirty);                          // the rename is still unsaved
        s.MarkSaved();
        Assert.False(s.Dirty);
    }
}

public class MapFileNameTests
{
    [Fact]
    public void Slugs_are_lower_case_with_underscores()
    {
        Assert.Equal("pillar_arena_test_map", MapFileNames.Slug(" Pillar Arena (test map) "));
        Assert.Equal("", MapFileNames.Slug("!!!"));
    }

    [Fact]
    public void Unique_slugs_count_up_past_taken_names()
    {
        var taken = new HashSet<string> { "hall", "hall_2" };
        Assert.Equal("hall_3", MapFileNames.UniqueSlug("Hall", taken.Contains));
        Assert.Equal("cave", MapFileNames.UniqueSlug("Cave", taken.Contains));
        Assert.Throws<MapException>(() => MapFileNames.UniqueSlug("???", taken.Contains));
    }
}

public class WallEdgeTests
{
    private static BattleMap Map() => new("walls", new HexLayout(10, new PixelPoint(20, 20), 6, 6));

    [Fact]
    public void A_lone_impassable_cell_has_six_wall_edges()
    {
        var map = Map();
        map.SetState(new HexCoord(2, 2), CellState.Impassable);
        Assert.Equal(6, map.WallEdges().Count);
    }

    [Fact]
    public void Edges_between_two_impassable_cells_and_along_the_grid_edge_are_not_walls()
    {
        var map = Map();
        map.SetState(new HexCoord(2, 2), CellState.Impassable);
        map.SetState(new HexCoord(3, 2), CellState.Impassable);   // side by side: one shared edge
        Assert.Equal(10, map.WallEdges().Count);
        var corner = Map();
        corner.SetState(new HexCoord(0, 0), CellState.Impassable); // top-left corner: only 2 neighbours on the grid
        Assert.Equal(2, corner.WallEdges().Count);
    }

    [Fact]
    public void Challenging_ground_next_to_impassable_is_a_wall_too()
    {
        var map = Map();
        map.SetState(new HexCoord(2, 2), CellState.Impassable);
        foreach (var n in new HexCoord(2, 2).Neighbors()) map.SetState(n, CellState.Challenging);
        Assert.Equal(6, map.WallEdges().Count);
        Assert.Empty(Map().WallEdges());
    }
}
