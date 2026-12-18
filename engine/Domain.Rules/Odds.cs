using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Rules;

/// <summary>Exact chance of each result tier for one bonus against one target, from every possible dice outcome.</summary>
public sealed record TierOdds(int Target, int Bonus, IReadOnlyDictionary<ResultTier, int> Counts, int Outcomes)
{
    public double Chance(ResultTier tier) => (double)Counts.GetValueOrDefault(tier) / Outcomes;

    /// <summary>Basic or better.</summary>
    public double SuccessChance => Counts.Where(kv => ResultClassifier.IsSuccess(kv.Key)).Sum(kv => kv.Value) / (double)Outcomes;
}

public sealed record RungOdds(Rung Rung, TierOdds Odds);

/// <summary>Odds tables for UI: reusable by the game, not tied to the log window.</summary>
public static class OddsCalculator
{
    /// <summary>Enumerates every outcome of the pack's dice (400 for 2d20) and grades each one.</summary>
    public static TierOdds For(RulesPack rules, int bonus, int target)
    {
        var counts = Enum.GetValues<ResultTier>().ToDictionary(t => t, _ => 0);
        int outcomes = 0;
        var dice = new int[rules.Dice.Count];
        Enumerate(0);
        return new TierOdds(target, bonus, counts, outcomes);

        void Enumerate(int index)
        {
            if (index == dice.Length)
            {
                counts[ResultClassifier.Classify(rules, dice, bonus, target)]++;
                outcomes++;
                return;
            }
            for (int face = 1; face <= rules.Dice.Faces; face++)
            {
                dice[index] = face;
                Enumerate(index + 1);
            }
        }
    }

    /// <summary>Odds against every rung in the pack.</summary>
    public static IReadOnlyList<RungOdds> ForAllRungs(RulesPack rules, int bonus) =>
        rules.Rungs.Select(r => new RungOdds(r, For(rules, bonus, r.Target))).ToList();

    /// <summary>Odds for an attribute and skill rank (plus any flat bonus) against every rung.</summary>
    public static IReadOnlyList<RungOdds> ForAllRungs(RulesPack rules, int attribute, int rank, int extraBonus = 0) =>
        ForAllRungs(rules, rules.RollBonusFor(attribute, rank) + extraBonus);
}
