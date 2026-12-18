using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Map;

/// <summary>
/// PROVISIONAL (2026-12-18): one area effect on the map, such as a fire zone or a fog cloud.
/// The effect owns its own record (cells, duration and later its rules), and the map only keeps an index
/// from each cell to the effects covering it. The effect applies itself, for example when a token inside it
/// starts its turn (see <see cref="BattleMap.EffectsOnTurnStart"/>). Whether cells should hold effects
/// instead is still an open design question; see docs/NOTES.md.
/// </summary>
public sealed class AreaEffect
{
    public AreaEffect(string id, string name, IEnumerable<HexCoord> cells, string? source = null, int? remainingRounds = null)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new MapException("An area effect needs an id.");
        if (remainingRounds is <= 0) throw new MapException($"Effect '{id}' must last at least 1 round.");
        Id = id;
        Name = string.IsNullOrWhiteSpace(name) ? id : name;
        Source = source;
        Cells = cells.Distinct().ToArray();
        if (Cells.Count == 0) throw new MapException($"Effect '{id}' covers no cells.");
        RemainingRounds = remainingRounds;
    }

    public string Id { get; }
    public string Name { get; }
    /// <summary>Who or what made the effect (a token id, a trap...), if anyone.</summary>
    public string? Source { get; }
    public IReadOnlyList<HexCoord> Cells { get; }
    /// <summary>Rounds left; null lasts until removed.</summary>
    public int? RemainingRounds { get; internal set; }
}
