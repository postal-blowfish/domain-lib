using System.Collections.Generic;
using System.Linq;

namespace Domain.Rules;

/// <summary>Graded result of a check. Messy exists only where an effect defines one; elsewhere it counts as a Fail.</summary>
public enum ResultTier
{
    Fail,
    Messy,
    Basic,
    Expert,
    Super,
    EpicSuper,
}

public static class ResultClassifier
{
    /// <summary>
    /// Grades one roll. A die at or above the Super face turns a success (Expert included) into a Super.
    /// On a miss, the pack's <see cref="OutcomeRules.SuperRescue"/> says what the 20 saves: by default only
    /// a roll in the Messy band becomes Basic (whether or not the effect defines a Messy result), and a roll
    /// below the band stays a Fail. Every die on its top face (double 20s) is an Epic Super.
    /// </summary>
    public static ResultTier Classify(RulesPack rules, IReadOnlyList<int> dice, int bonus, int target)
    {
        var o = rules.Outcomes;
        int total = dice.Sum() + bonus;
        bool inMessyBand = total < target && total >= target - o.MessyMargin;

        if (dice.Count >= 2 && dice.All(d => d == rules.Dice.Faces))
            return ResultTier.EpicSuper;
        if (dice.Any(d => d >= o.SuperMinFace))
        {
            if (total >= target) return ResultTier.Super;
            if (o.SuperRescue == SuperRescue.AnyMiss) return ResultTier.Basic;
            if (o.SuperRescue == SuperRescue.MessyBand && inMessyBand) return ResultTier.Basic;
            // Not rescued: graded like any other miss below.
        }
        if (total >= target + o.ExpertMargin) return ResultTier.Expert;
        if (total >= target) return ResultTier.Basic;
        if (total >= target - o.MessyMargin) return ResultTier.Messy;
        return ResultTier.Fail;
    }

    public static bool IsSuccess(ResultTier tier) => tier >= ResultTier.Basic;
}
