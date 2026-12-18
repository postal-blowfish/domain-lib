using Domain.Map;

namespace Domain.Map.Tests;

internal static class TestData
{
    public static string ArenaJson =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "arena_floor.map.json"));

    public static BattleMap Arena() => BattleMap.Load(ArenaJson);

    /// <summary>A small hand-made map: 4x3, size 10, origin 10,10. Cell 1,1 challenging, 2,0 impassable.</summary>
    public static BattleMap Small() => BattleMap.Load("""
        {
          "format": "domain_rpg_map", "version": 1, "name": "Small",
          "grid": { "orientation": "pointy_top", "offset_layout": "odd_rows_shifted_right",
                    "hex_size_px": 10, "origin_px": [10, 10], "columns": 4, "rows": 3 },
          "default_state": "clear",
          "states": ["clear", "challenging", "impassable"],
          "cells": [ {"col": 1, "row": 1, "state": "challenging"}, {"col": 2, "row": 0, "state": "impassable"} ]
        }
        """);
}
