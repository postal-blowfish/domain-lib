using Domain.Rules;

namespace Domain.Rules.Tests;

public class OutcomeAndOddsTests
{
    private static RulesPack Rules => TestData.Rules();

    [Theory]
    [InlineData(10, 10, 2, 22, ResultTier.Basic)]       // 22 meets 22
    [InlineData(10, 9, 2, 22, ResultTier.Messy)]        // 21: 1 under
    [InlineData(10, 7, 2, 22, ResultTier.Messy)]        // 19: 3 under
    [InlineData(10, 6, 2, 22, ResultTier.Fail)]         // 18: 4 under
    [InlineData(15, 17, 0, 22, ResultTier.Expert)]      // 32: 10 over
    [InlineData(15, 16, 0, 22, ResultTier.Basic)]       // 31: 9 over
    [InlineData(20, 1, 0, 22, ResultTier.Basic)]        // 21 would fail; the 20 makes it a success
    [InlineData(20, 1, 0, 40, ResultTier.Basic)]        // even far short
    [InlineData(20, 5, 0, 22, ResultTier.Super)]        // success with a 20
    [InlineData(20, 19, 10, 22, ResultTier.Super)]      // would be Expert; a 20 is never Expert
    [InlineData(3, 20, 0, 22, ResultTier.Super)]        // either die
    [InlineData(20, 20, 0, 58, ResultTier.EpicSuper)]
    public void Rolls_are_graded(int d1, int d2, int bonus, int target, ResultTier expected)
    {
        Assert.Equal(expected, ResultClassifier.Classify(Rules, new[] { d1, d2 }, bonus, target));
    }

    [Fact]
    public void Odds_cover_all_400_outcomes()
    {
        var odds = OddsCalculator.For(Rules, 8, 22);
        Assert.Equal(400, odds.Outcomes);
        Assert.Equal(400, odds.Counts.Values.Sum());
        Assert.Equal(1, odds.Counts[ResultTier.EpicSuper]);
        Assert.Equal(38, odds.Counts[ResultTier.Super]); // 39 rolls show a 20, one is double 20s
    }

    // Chance of Basic or better, checked against the Redesign doc's table. Most cases need
    // 21 or less on the dice, so a 20 never changes the answer.
    [Theory]
    [InlineData(1, 1, "Competent", 57.25)]
    [InlineData(2, 1, "Competent", 66.0)]
    [InlineData(4, 1, "Competent", 80.5)]
    [InlineData(4, 4, "Epic", 80.5)]
    [InlineData(3, 3, "Master", 66.0)]
    [InlineData(6, 4, "Epic", 99.25)]
    [InlineData(6, 4, "Mythic", 73.75)]
    // Needs 22+ / 28+ on the dice, so a 20 matters. The doc table says 47% / 23%, which leaves out the 20 rule.
    [InlineData(6, 4, "Transcendent", 48.0)]
    [InlineData(6, 4, "Godlike", 26.25)]
    public void Odds_match_the_design_table(int attribute, int rank, string rung, double percent)
    {
        var row = OddsCalculator.ForAllRungs(Rules, attribute, rank).Single(r => r.Rung.Name == rung);
        Assert.Equal(percent, row.Odds.SuccessChance * 100, 2);
    }

    [Fact]
    public void A_20_lifts_long_shots()
    {
        // Attribute 1 at Epic needs 29 on the dice: 78 rolls make it, plus 16 more with a 20 on one die.
        var row = OddsCalculator.ForAllRungs(Rules, 1, 4).Single(r => r.Rung.Name == "Epic");
        Assert.Equal(94, row.Odds.Counts.Where(kv => ResultClassifier.IsSuccess(kv.Key)).Sum(kv => kv.Value));
    }

    [Fact]
    public void Extra_bonus_is_added()
    {
        var withBonus = OddsCalculator.ForAllRungs(Rules, 4, 1, extraBonus: 2);
        Assert.All(withBonus, r => Assert.Equal(10, r.Odds.Bonus));
    }
}
