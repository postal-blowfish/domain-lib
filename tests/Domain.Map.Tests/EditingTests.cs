using Domain.Map;

namespace Domain.Map.Tests;

public class LineAndCoverTests
{
    [Fact]
    public void Lines_step_one_cell_at_a_time_and_include_both_ends()
    {
        var a = new HexCoord(2, 3);
        foreach (var b in new[] { new HexCoord(9, 3), new HexCoord(2, 11), new HexCoord(7, 8), new HexCoord(0, 0), a })
        {
            var line = a.LineTo(b).ToList();
            Assert.Equal(a, line[0]);
            Assert.Equal(b, line[^1]);
            Assert.Equal(a.DistanceTo(b) + 1, line.Count);
            for (int i = 1; i < line.Count; i++) Assert.Equal(1, line[i - 1].DistanceTo(line[i]));
        }
    }

    [Fact]
    public void Cover_image_matches_the_arena_grid()
    {
        var layout = HexLayout.CoverImage(48, new PixelPoint(26.339, 16), 2048, 2048);
        Assert.Equal((25, 29), (layout.Columns, layout.Rows));
        var bigger = HexLayout.CoverImage(96, new PixelPoint(26.339, 16), 2048, 2048);
        Assert.True(bigger.Columns < 25 && bigger.Rows < 29);
        Assert.Throws<MapException>(() => HexLayout.CoverImage(0, new PixelPoint(0, 0), 100, 100));
    }

    [Fact]
    public void Rounding_finds_the_cell_under_fractional_coordinates()
    {
        Assert.Equal(new HexCoord(3, 4), HexCoord.RoundAxial(new HexCoord(3, 4).Q + 0.2, 4 - 0.2));
    }
}

public class SaveTests
{
    [Fact]
    public void Arena_survives_a_save_and_reload()
    {
        var map = TestData.Arena();
        var again = BattleMap.Load(map.ToJson());
        Assert.Equal(map.Name, again.Name);
        Assert.Equal(map.Image, again.Image);
        Assert.Equal((map.ImageWidth, map.ImageHeight), (again.ImageWidth, again.ImageHeight));
        Assert.Equal(map.Layout.Size, again.Layout.Size);
        Assert.Equal(map.Layout.Origin, again.Layout.Origin);
        Assert.Equal((map.Layout.Columns, map.Layout.Rows), (again.Layout.Columns, again.Layout.Rows));
        Assert.All(map.Layout.AllCells(), c => Assert.Equal(map.StateOf(c), again.StateOf(c)));
    }

    [Fact]
    public void Saved_file_lists_only_cells_that_are_not_clear()
    {
        var map = TestData.Small();
        string json = map.ToJson();
        Assert.Contains("\"domain_rpg_map\"", json);
        Assert.Contains("{\"col\": 1, \"row\": 1, \"state\": \"challenging\"}", json);
        Assert.Contains("{\"col\": 2, \"row\": 0, \"state\": \"impassable\"}", json);
        Assert.DoesNotContain("\"clear\"}", json);
    }

    [Fact]
    public void Names_with_quotes_are_escaped()
    {
        var map = new BattleMap("The \"Pit\"", new HexLayout(10, new PixelPoint(10, 10), 2, 2), image: "pit.png", imageWidth: 40, imageHeight: 40);
        var again = BattleMap.Load(map.ToJson());
        Assert.Equal("The \"Pit\"", again.Name);
        Assert.Contains("\"cells\": []", map.ToJson());
    }

    [Fact]
    public void Changing_the_layout_keeps_states_where_cells_overlap()
    {
        var map = TestData.Small();
        var wider = map.WithLayout(new HexLayout(10, new PixelPoint(10, 10), 6, 3));
        Assert.Equal(CellState.Challenging, wider.StateOf(new(1, 1)));
        Assert.Equal(CellState.Clear, wider.StateOf(new(5, 2)));
        var smaller = map.WithLayout(new HexLayout(10, new PixelPoint(10, 10), 1, 1));
        Assert.Equal(CellState.Clear, smaller.StateOf(new(0, 0)));
    }
}

public class BrightnessTests
{
    /// <summary>An image whose left half is black and right half white.</summary>
    private static byte[] HalfDark(int w, int h)
    {
        var rgb = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
            for (int x = w / 2; x < w; x++)
                rgb[(y * w + x) * 3] = rgb[(y * w + x) * 3 + 1] = rgb[(y * w + x) * 3 + 2] = 255;
        return rgb;
    }

    [Fact]
    public void Cells_read_dark_on_the_dark_half_and_bright_on_the_light_half()
    {
        var layout = HexLayout.CoverImage(10, new PixelPoint(9, 10), 200, 100);
        var b = BrightnessSampler.Sample(HalfDark(200, 100), 200, 100, layout);
        Assert.Equal(0, b[new HexCoord(1, 2)], 6);
        Assert.Equal(1, b[new HexCoord(layout.Columns - 2, 2)], 6);
        // Every cell whose centre is on the image gets a reading; cells hanging off the edge are skipped.
        var onImage = layout.AllCells().Where(c => layout.CenterOf(c).X < 200 && layout.CenterOf(c).Y < 100).ToList();
        Assert.All(onImage, c => Assert.True(b.ContainsKey(c)));
        Assert.True(b.Count < layout.Columns * layout.Rows);
    }

    [Fact]
    public void Short_image_data_is_refused() =>
        Assert.Throws<MapException>(() => BrightnessSampler.Sample(new byte[10], 200, 100, new HexLayout(10, new PixelPoint(0, 0), 2, 2)));
}

public class EditSessionTests
{
    private static MapEditSession Session(int depth = 3) => new(TestData.Small(), depth);

    [Fact]
    public void One_stroke_is_one_undo_step()
    {
        var s = Session();
        s.BeginStroke();
        Assert.True(s.Paint(new(0, 0), CellState.Impassable));
        Assert.True(s.Paint(new(1, 0), CellState.Impassable));
        s.EndStroke();
        Assert.True(s.Dirty);
        Assert.Equal(1, s.UndoCount);
        Assert.True(s.Undo());
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(0, 0)));
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(1, 0)));
        Assert.False(s.Dirty);
        Assert.False(s.Undo());
    }

    [Fact]
    public void A_cancelled_stroke_leaves_no_trace()
    {
        var s = Session();
        s.BeginStroke();
        s.Paint(new(0, 0), CellState.Impassable);
        s.EndStroke();
        s.BeginStroke();
        s.Paint(new(1, 0), CellState.Impassable);
        s.CancelStroke();
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(1, 0)));
        Assert.DoesNotContain(new HexCoord(1, 0), s.HandPainted);
        Assert.Equal(CellState.Impassable, s.Map.StateOf(new(0, 0)));   // the earlier stroke stays
        Assert.Equal(1, s.UndoCount);
        Assert.True(s.Dirty);
    }

    [Fact]
    public void Strokes_that_change_nothing_do_not_use_an_undo_step()
    {
        var s = Session();
        s.BeginStroke();
        Assert.False(s.Paint(new(0, 0), CellState.Clear));
        s.EndStroke();
        Assert.Equal(0, s.UndoCount);
        Assert.False(s.Dirty);
    }

    [Fact]
    public void Undo_keeps_only_the_last_few_steps_and_the_depth_can_change()
    {
        var s = Session(depth: 3);
        for (int i = 0; i < 4; i++)
        {
            s.BeginStroke();
            s.Paint(new(i, 2), CellState.Impassable);
            s.EndStroke();
        }
        Assert.Equal(3, s.UndoCount);
        while (s.Undo()) { }
        Assert.Equal(CellState.Impassable, s.Map.StateOf(new(0, 2)));   // the oldest stroke fell off
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(1, 2)));

        var deep = Session(depth: 5);
        for (int i = 0; i < 4; i++) { deep.BeginStroke(); deep.Paint(new(i, 2), CellState.Impassable); deep.EndStroke(); }
        Assert.Equal(4, deep.UndoCount);
        deep.UndoDepth = 2;
        Assert.Equal(2, deep.UndoCount);

        var none = Session(depth: 0);
        none.Paint(new(0, 2), CellState.Impassable);
        none.EndStroke();
        Assert.False(none.Undo());
    }

    [Fact]
    public void Saving_then_undoing_counts_as_unsaved()
    {
        var s = Session();
        s.Paint(new(0, 0), CellState.Impassable);
        s.EndStroke();
        s.MarkSaved();
        Assert.False(s.Dirty);
        s.Undo();
        Assert.True(s.Dirty);
    }

    [Fact]
    public void Dragging_the_grid_is_one_undo_step()
    {
        var s = Session();
        s.SetGrid(11, new PixelPoint(10, 10));
        s.SetGrid(12, new PixelPoint(10, 10));
        s.SetGrid(13, new PixelPoint(12, 10));
        Assert.Equal(1, s.UndoCount);
        Assert.Equal(13, s.Map.Layout.Size);
        Assert.True(s.Dirty);
        s.Undo();
        Assert.Equal(10, s.Map.Layout.Size);
        Assert.Equal(new PixelPoint(10, 10), s.Map.Layout.Origin);
    }

    [Fact]
    public void The_working_copy_has_no_tokens_and_does_not_touch_the_original()
    {
        var original = TestData.Small();
        original.Place("knight", new(0, 0));
        var s = new MapEditSession(original);
        Assert.Empty(s.Map.Tokens);
        s.Paint(new(0, 1), CellState.Impassable);
        Assert.Equal(CellState.Clear, original.StateOf(new(0, 1)));
    }

    private static Dictionary<HexCoord, double> Bright(BattleMap map, double value, params (HexCoord cell, double b)[] dark)
    {
        var d = map.Layout.AllCells().ToDictionary(c => c, _ => value);
        foreach (var (cell, b) in dark) d[cell] = b;
        return d;
    }

    [Fact]
    public void Auto_read_marks_dark_cells_impassable_and_leaves_hand_painted_and_challenging_alone()
    {
        var s = Session();   // 1,1 challenging, 2,0 impassable
        s.Paint(new(3, 0), CellState.Clear);       // hand-painted clear, though it's dark
        s.EndStroke();
        var b = Bright(s.Map, 0.8, (new(0, 0), 0.1), (new(3, 0), 0.1), (new(1, 1), 0.1));
        int changed = s.ApplyAutoRead(b, 0.3);
        Assert.Equal(CellState.Impassable, s.Map.StateOf(new(0, 0)));
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(3, 0)));          // hand-painted wins
        Assert.Equal(CellState.Challenging, s.Map.StateOf(new(1, 1)));    // never decides challenging
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(2, 0)));          // bright, so auto-read clears it
        Assert.Equal(2, changed);
        // Moving the threshold again is the same undo step.
        s.ApplyAutoRead(b, 0.05);
        s.ApplyAutoRead(b, 0.2);
        Assert.Equal(1, s.UndoCount);   // the clear-over-clear stroke changed nothing, so only auto-read is a step
        s.Undo();
        Assert.Equal(CellState.Impassable, s.Map.StateOf(new(2, 0)));
        Assert.Equal(CellState.Clear, s.Map.StateOf(new(0, 0)));
    }

    [Fact]
    public void Borderline_cells_are_near_the_threshold_and_not_hand_painted_or_challenging()
    {
        var s = Session();
        s.Paint(new(3, 0), CellState.Clear);
        s.EndStroke();
        var b = Bright(s.Map, 0.9, (new(0, 0), 0.31), (new(0, 1), 0.27), (new(3, 0), 0.3), (new(1, 1), 0.3), (new(0, 2), 0.2));
        var border = s.Borderline(b, 0.3);
        Assert.Equal(new HashSet<HexCoord> { new(0, 0), new(0, 1) }, border);
    }
}
