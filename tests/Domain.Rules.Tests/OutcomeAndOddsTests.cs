using Domain.Rules;

namespace Domain.Rules.Tests;

public class OutcomeAndOddsTests
{
    private static RulesPack Rules => TestData.Rules();

    private static RulesPack RulesWithRescue(string rescue) =>
        RulesPack.Load(TestData.RulesJson.Replace("\"superRescue\": \"MessyBand\"", $"\"superRescue\": \"{rescue}\""));

    [Fact]
    public void Shipping_pack_rescues_only_the_messy_band()
    {
        Assert.Equal(SuperRescue.MessyBand, Rules.Outcomes.SuperRescue);
    }

    [Theory]
    [InlineData(10, 10, 2, 22, ResultTier.Basic)]       // 22 meets 22
    [InlineData(10, 9, 2, 22, ResultTier.Messy)]        // 21: 1 under
    [InlineData(10, 7, 2, 22, ResultTier.Messy)]        // 19: 3 under
    [InlineData(10, 6, 2, 22, ResultTier.Fail)]         // 18: 4 under
    [InlineData(15, 17, 0, 22, ResultTier.Expert)]      // 32: 10 over
    [InlineData(15, 16, 0, 22, ResultTier.Basic)]       // 31: 9 over
    [InlineData(20, 1, 0, 22, ResultTier.Basic)]        // 21: in the Messy band, the 20 saves it
    [InlineData(20, 1, 0, 24, ResultTier.Basic)]        // 21: 3 under, edge of the band, saved
    [InlineData(20, 1, 0, 25, ResultTier.Fail)]         // 21: 4 under, below the band, stays a Fail
    [InlineData(20, 1, 0, 40, ResultTier.Fail)]         // far short: no rescue
    [InlineData(20, 5, 0, 22, ResultTier.Super)]        // success with a 20
    [InlineData(20, 19, 10, 22, ResultTier.Super)]      // would be Expert; a 20 is never Expert
    [InlineData(3, 20, 0, 22, ResultTier.Super)]        // either die
    [InlineData(20, 20, 0, 58, ResultTier.EpicSuper)]
    public void Rolls_are_graded(int d1, int d2, int bonus, int target, ResultTier expected)
    {
        Assert.Equal(expected, ResultClassifier.Classify(Rules, new[] { d1, d2 }, bonus, target));
    }

    [Theory]
    [InlineData("None", 22, ResultTier.Messy)]      // no rescue: 21 vs 22 is Messy
    [InlineData("None", 40, ResultTier.Fail)]
    [InlineData("AnyMiss", 40, ResultTier.Basic)]   // the earlier rule
    [InlineData("MessyBand", 40, ResultTier.Fail)]
    public void Rescue_rule_is_set_in_the_pack(string rescue, int target, ResultTier expected)
    {
        Assert.Equal(expected, ResultClassifier.Classify(RulesWithRescue(rescue), new[] { 20, 1 }, 0, target));
    }

    [Fact]
    public void Unknown_rescue_setting_fails_at_load()
    {
        Assert.Throws<RulesException>(() => RulesWithRescue("Sometimes"));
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
    // Needs 22+ / 28+ on the dice, so a 20 in the Messy band matters. The doc table (47% / 23%) leaves the 20 out.
    [InlineData(6, 4, "Transcendent", 48.0)]   // 20+1 = 21 is 1 under: saved
    [InlineData(6, 4, "Godlike", 24.25)]       // 20+5..20+7 saved, 20+1..20+4 stay Fails
    public void Odds_match_the_design_table(int attribute, int rank, string rung, double percent)
    {
        var row = OddsCalculator.ForAllRungs(Rules, attribute, rank).Single(r => r.Rung.Name == rung);
        Assert.Equal(percent, row.Odds.SuccessChance * 100, 2);
    }

    [Fact]
    public void A_20_only_saves_near_misses()
    {
        // Attribute 1 at Epic needs 29 on the dice: 78 rolls make it, plus 6 with a 20 and a 6-8 (26-28, within 3).
        var row = OddsCalculator.ForAllRungs(Rules, 1, 4).Single(r => r.Rung.Name == "Epic");
        Assert.Equal(84, row.Odds.Counts.Where(kv => ResultClassifier.IsSuccess(kv.Key)).Sum(kv => kv.Value));
    }

    [Fact]
    public void No_luck_floor_on_hopeless_rolls()
    {
        // Bonus 1 against Godlike (58): only double 20s (Epic Super) succeed.
        var odds = OddsCalculator.For(Rules, 1, 58);
        Assert.Equal(1, odds.Counts.Where(kv => ResultClassifier.IsSuccess(kv.Key)).Sum(kv => kv.Value));
        Assert.Equal(1, odds.Counts[ResultTier.EpicSuper]);
    }

    [Fact]
    public void Extra_bonus_is_added()
    {
        var withBonus = OddsCalculator.ForAllRungs(Rules, 4, 1, extraBonus: 2);
        Assert.All(withBonus, r => Assert.Equal(10, r.Odds.Bonus));
    }
}
