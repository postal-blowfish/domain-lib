using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Map;

/// <summary>A cell a token can reach this turn: total cost from where it stands, and the way there.</summary>
public sealed record ReachCell(HexCoord Cell, int Cost, int ChallengingEntered, IReadOnlyList<HexCoord> Path);

/// <summary>
/// Where a token can go this turn. <see cref="MoveBudget"/> is what's left of its normal movement and
/// <see cref="DashBudget"/> what's left of double movement; a cell is in reach when its cost fits the budget.
/// </summary>
public sealed class Reach
{
    internal Reach(string tokenId, HexCoord from, int moveBudget, int dashBudget, Dictionary<HexCoord, ReachCell> cells)
    {
        TokenId = tokenId;
        From = from;
        MoveBudget = moveBudget;
        DashBudget = dashBudget;
        Cells = cells;
    }

    public string TokenId { get; }
    public HexCoord From { get; }
    public int MoveBudget { get; }
    public int DashBudget { get; }
    /// <summary>Every reachable cell within the dash budget (the token's own cell not included).</summary>
    public IReadOnlyDictionary<HexCoord, ReachCell> Cells { get; }

    public bool InMove(HexCoord cell) => Cells.TryGetValue(cell, out var r) && r.Cost <= MoveBudget;
    public bool InDash(HexCoord cell) => Cells.TryGetValue(cell, out var r) && r.Cost > MoveBudget;
}

/// <summary>
/// Token movement on a map. Each token has a movement value (cells per turn) and may move up to double that
/// in a turn (the second half shown as a separate band). Entering a cell costs 1, except:
/// <list type="bullet">
/// <item>impassable cells can't be entered;</item>
/// <item>cells holding another token can't be entered (no moving through or onto them, for now);</item>
/// <item>challenging cells cost 1.5 each. In whole points that alternates within a turn: the 1st one entered
/// costs 2, the 2nd costs 1, the 3rd costs 2, and so on. The count carries over between moves in the same
/// turn.</item>
/// </list>
/// Movement spent and the challenging count reset with <see cref="NewRound"/> (there is no turn tracker yet).
/// </summary>
public sealed class MovementTracker
{
    private sealed class TurnState
    {
        public int Speed;
        public int Spent;
        public int ChallengingEntered;
    }

    private readonly Dictionary<string, TurnState> _tokens = new(StringComparer.OrdinalIgnoreCase);

    public void Register(string tokenId, int speed)
    {
        if (speed < 0) throw new MapException($"Movement for '{tokenId}' can't be negative.");
        _tokens[tokenId] = new TurnState { Speed = speed };
    }

    public int Speed(string tokenId) => State(tokenId).Speed;
    public int Spent(string tokenId) => State(tokenId).Spent;
    public int ChallengingEntered(string tokenId) => State(tokenId).ChallengingEntered;

    /// <summary>Starts a new round: every token's movement spent and challenging count go back to 0.</summary>
    public void NewRound()
    {
        foreach (var t in _tokens.Values) { t.Spent = 0; t.ChallengingEntered = 0; }
    }

    private TurnState State(string tokenId) =>
        _tokens.TryGetValue(tokenId, out var s) ? s : throw new MapException($"Token '{tokenId}' has no movement value.");

    /// <summary>The cost of entering a cell, given how many challenging cells were entered this turn; null if it can't be entered.</summary>
    public static int? EntryCost(CellState state, int challengingSoFar) => state switch
    {
        CellState.Impassable => null,
        CellState.Challenging => challengingSoFar % 2 == 0 ? 2 : 1,
        _ => 1,
    };

    public Reach ReachOf(BattleMap map, string tokenId)
    {
        var s = State(tokenId);
        var from = map.CellOf(tokenId) ?? throw new MapException($"Token '{tokenId}' is not on the map.");
        int move = Math.Max(0, s.Speed - s.Spent);
        int dash = Math.Max(0, 2 * s.Speed - s.Spent);
        return new Reach(tokenId, from, move, dash, Search(map, tokenId, from, s.ChallengingEntered, dash));
    }

    /// <summary>
    /// The cheapest way to every cell the token could ever walk to from where it stands, ignoring this turn's
    /// budget (for showing how far out of reach a cell is). Cells it can't get to at all are left out.
    /// </summary>
    public IReadOnlyDictionary<HexCoord, ReachCell> PathsFrom(BattleMap map, string tokenId)
    {
        var s = State(tokenId);
        var from = map.CellOf(tokenId) ?? throw new MapException($"Token '{tokenId}' is not on the map.");
        return Search(map, tokenId, from, s.ChallengingEntered, int.MaxValue / 2);
    }

    /// <summary>Moves a token along the cheapest way to a cell in reach, spending its movement. Returns the step taken.</summary>
    public ReachCell Move(BattleMap map, string tokenId, HexCoord to)
    {
        var reach = ReachOf(map, tokenId);
        if (!reach.Cells.TryGetValue(to, out var step))
            throw new MapException($"{tokenId} can't reach {to} this turn.");
        map.Move(tokenId, to);
        var s = State(tokenId);
        s.Spent += step.Cost;
        s.ChallengingEntered = step.ChallengingEntered;
        return step;
    }

    /// <summary>
    /// Cheapest cost to every cell within a budget. The cost of a challenging cell depends on how many came
    /// before it, so the search keeps the best way to each cell for an even and an odd count separately.
    /// </summary>
    internal static Dictionary<HexCoord, ReachCell> Search(BattleMap map, string tokenId, HexCoord from, int challengingSoFar, int budget)
    {
        var best = new Dictionary<(HexCoord, int), (int Cost, int Count)>();
        var previous = new Dictionary<(HexCoord, int), (HexCoord, int)>();
        var queue = new PriorityQueue<(HexCoord Cell, int Parity, int Count), int>();
        var start = (from, challengingSoFar % 2);
        best[start] = (0, challengingSoFar);
        queue.Enqueue((from, challengingSoFar % 2, challengingSoFar), 0);

        while (queue.TryDequeue(out var node, out int cost))
        {
            var key = (node.Cell, node.Parity);
            if (best[key].Cost < cost) continue;
            foreach (var next in node.Cell.Neighbors())
            {
                if (!map.Layout.Contains(next)) continue;
                if (map.InhabitantsOf(next).Any(t => !string.Equals(t, tokenId, StringComparison.OrdinalIgnoreCase))) continue;
                var state = map.StateOf(next);
                if (EntryCost(state, node.Count) is not int step) continue;
                int count = node.Count + (state == CellState.Challenging ? 1 : 0);
                int total = cost + step;
                if (total > budget) continue;
                var nextKey = (next, count % 2);
                if (best.TryGetValue(nextKey, out var known) && known.Cost <= total) continue;
                best[nextKey] = (total, count);
                previous[nextKey] = key;
                queue.Enqueue((next, count % 2, count), total);
            }
        }

        var result = new Dictionary<HexCoord, ReachCell>();
        foreach (var ((cell, parity), (cost, count)) in best)
        {
            if (cell == from) continue;
            if (result.TryGetValue(cell, out var have) && have.Cost <= cost) continue;
            var path = new List<HexCoord>();
            for (var k = (cell, parity); k != start; k = previous[k]) path.Add(k.Item1);
            path.Reverse();
            result[cell] = new ReachCell(cell, cost, count, path);
        }
        return result;
    }
}
