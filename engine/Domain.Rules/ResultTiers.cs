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
    /// Grades one roll. A die at or above the Super face turns a Fail or Messy into Basic and a success
    /// (Expert included) into Super; such a roll is never Fail, Messy or Expert. Every die on its top face
    /// (double 20s) is an Epic Super.
    /// </summary>
    public static ResultTier Classify(RulesPack rules, IReadOnlyList<int> dice, int bonus, int target)
    {
        var o = rules.Outcomes;
        int total = dice.Sum() + bonus;

        if (dice.Count >= 2 && dice.All(d => d == rules.Dice.Faces))
            return ResultTier.EpicSuper;
        if (dice.Any(d => d >= o.SuperMinFace))
            return total >= target ? ResultTier.Super : ResultTier.Basic;
        if (total >= target + o.ExpertMargin) return ResultTier.Expert;
        if (total >= target) return ResultTier.Basic;
        if (total >= target - o.MessyMargin) return ResultTier.Messy;
        return ResultTier.Fail;
    }

    public static bool IsSuccess(ResultTier tier) => tier >= ResultTier.Basic;
}
