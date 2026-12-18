using Domain.Map;

namespace Domain.Map.Tests;

public class MapLoadTests
{
    [Fact]
    public void Arena_loads_with_its_grid_and_image()
    {
        var map = TestData.Arena();
        Assert.Equal("Pillar Arena (test map)", map.Name);
        Assert.Equal("arena_floor.png", map.Image);
        Assert.Equal((2048, 2048), (map.ImageWidth, map.ImageHeight));
        Assert.Equal(25, map.Layout.Columns);
        Assert.Equal(29, map.Layout.Rows);
        Assert.Equal(48, map.Layout.Size);
        Assert.Equal(new PixelPoint(26.339, 16), map.Layout.Origin);
        Assert.Equal(5, map.FeetPerCell);
    }

    [Fact]
    public void Arena_cell_states_match_the_file()
    {
        var map = TestData.Arena();
        Assert.Equal(CellState.Impassable, map.StateOf(new(0, 0)));
        Assert.Equal(CellState.Challenging, map.StateOf(new(7, 6)));
        Assert.Equal(CellState.Challenging, map.StateOf(new(15, 15)));
        Assert.Equal(CellState.Clear, map.StateOf(new(12, 12)));   // centre of the arena, not listed
        Assert.Equal(CellState.Clear, map.StateOf(new(11, 27)));   // the entrance corridor gap
        // Counts from the file: 454 listed cells, 41 of them challenging; everything else defaults to clear.
        int challenging = map.CellsWithState(CellState.Challenging).Count();
        int impassable = map.CellsWithState(CellState.Impassable).Count();
        Assert.Equal(41, challenging);
        Assert.Equal(454 - 41, impassable);
        Assert.Equal(25 * 29 - 454, map.CellsWithState(CellState.Clear).Count());
    }

    [Fact]
    public void Arena_pixels_land_in_the_right_cells()
    {
        var map = TestData.Arena();
        // The preview image labels cell 12,12 at about (1020, 880) image pixels.
        Assert.Equal(new HexCoord(12, 12), map.Layout.CellAt(new PixelPoint(1024, 880)));
    }

    private static string Small(string replaceFrom = "", string replaceTo = "")
    {
        const string json = """
            {
              "format": "domain_rpg_map", "version": 1, "name": "Small",
              "grid": { "orientation": "pointy_top", "offset_layout": "odd_rows_shifted_right",
                        "hex_size_px": 10, "origin_px": [10, 10], "columns": 4, "rows": 3 },
              "default_state": "clear",
              "states": ["clear", "challenging", "impassable"],
              "cells": [ {"col": 1, "row": 1, "state": "challenging"} ]
            }
            """;
        return replaceFrom == "" ? json : json.Replace(replaceFrom, replaceTo);
    }

    [Fact]
    public void Small_map_loads() => Assert.Equal(CellState.Challenging, BattleMap.Load(Small()).StateOf(new(1, 1)));

    [Theory]
    [InlineData("\"domain_rpg_map\"", "\"other\"", "format")]
    [InlineData("\"version\": 1", "\"version\": 2", "version 2")]
    [InlineData("pointy_top", "flat_top", "orientation")]
    [InlineData("odd_rows_shifted_right", "even_rows_shifted_right", "layout")]
    [InlineData("\"hex_size_px\": 10", "\"hex_size_px\": 0", "size")]
    [InlineData("\"columns\": 4", "\"columns\": 0", "column")]
    [InlineData("[10, 10]", "[10]", "origin_px")]
    [InlineData("\"col\": 1, \"row\": 1", "\"col\": 4, \"row\": 1", "outside")]
    [InlineData("\"state\": \"challenging\"", "\"state\": \"lava\"", "lava")]
    [InlineData("\"default_state\": \"clear\"", "\"default_state\": \"mud\"", "mud")]
    [InlineData("\"clear\", \"challenging\", \"impassable\"", "\"clear\", \"impassable\"", "not in the states list")]
    [InlineData("{\"col\": 1, \"row\": 1, \"state\": \"challenging\"}",
                "{\"col\": 1, \"row\": 1, \"state\": \"challenging\"}, {\"col\": 1, \"row\": 1, \"state\": \"clear\"}", "twice")]
    public void Bad_map_files_are_refused_with_a_reason(string from, string to, string expected)
    {
        var e = Assert.Throws<MapException>(() => BattleMap.Load(Small(from, to)));
        Assert.Contains(expected, e.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Broken_json_is_a_map_error() =>
        Assert.Throws<MapException>(() => BattleMap.Load("{ not json"));
}
