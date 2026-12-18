using Domain.Rules;

namespace Domain.Rules.Tests;

public class RulesPackTests
{
    [Fact]
    public void Shipping_pack_loads()
    {
        var rules = TestData.Rules();
        Assert.Equal("domain-core", rules.Id);
        Assert.Equal(2, rules.Dice.Count);
        Assert.Equal(20, rules.Dice.Faces);
        Assert.Equal(new[] { 18, 22, 26, 30, 34, 40, 46, 52, 58 }, rules.Rungs.Select(r => r.Target));
        Assert.Equal(new[] { "Body", "Mind", "Ego" }, rules.Domains.Select(d => d.Name));
        Assert.Equal(4, rules.MaxRank);
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(10, 1)] [InlineData(11, 2)] [InlineData(20, 2)]
    [InlineData(21, 3)] [InlineData(31, 4)] [InlineData(40, 4)] [InlineData(41, 5)] [InlineData(50, 5)]
    public void Tier_changes_on_levels_ending_in_1(int level, int tier)
    {
        Assert.Equal(tier, TestData.Rules().TierFor(level));
    }

    [Theory]
    [InlineData(4, 0, 4)]   // untrained still adds the attribute
    [InlineData(4, 1, 8)]
    [InlineData(4, 3, 16)]
    [InlineData(6, 4, 30)]
    public void Roll_bonus_is_attribute_times_one_plus_rank(int attribute, int rank, int expected)
    {
        Assert.Equal(expected, TestData.Rules().RollBonusFor(attribute, rank));
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(11, 4)]
    [InlineData(41, 7)]
    [InlineData(46, 8)]
    public void Domain_points_grow_with_level(int level, int points)
    {
        Assert.Equal(points, TestData.Rules().CharacterCreation.DomainPointsAt(level));
    }

    [Theory]
    [InlineData(1, 0)] [InlineData(2, 1)] [InlineData(3, 2)] [InlineData(4, 4)] [InlineData(6, 8)]
    public void Attribute_points_above_3_cost_double(int value, int cost)
    {
        Assert.Equal(cost, TestData.Rules().CharacterCreation.AttributeCost(value));
    }

    [Theory]
    [InlineData("rollBonus", "ATTRIBUTE * (1 + RANK) + 1d4")]  // dice
    [InlineData("rollBonus", "ATTRIBUTE / 2")]                 // division is off
    [InlineData("rollBonus", "ATTRIBUTE * (1 + RANKS)")]       // typo in a name
    [InlineData("recharge", "(DOMAIN + BONUS) * TIER | 5")]    // target
    [InlineData("poolMax", "SPECIES_BASE +")]                  // syntax
    [InlineData("trackMax", "")]                               // missing
    public void Bad_formulas_fail_at_load(string key, string text)
    {
        var json = TestData.RulesWithFormula(key, text);
        Assert.Throws<RulesException>(() => RulesPack.Load(json));
    }

    [Fact]
    public void Formulas_can_be_changed_in_data()
    {
        var rules = RulesPack.Load(TestData.RulesWithFormula("rollBonus", "ATTRIBUTE * RANK"));
        Assert.Equal(0, rules.RollBonusFor(4, 0));
        Assert.Equal(12, rules.RollBonusFor(4, 3));
    }

    [Fact]
    public void Broken_json_is_reported()
    {
        Assert.Throws<RulesException>(() => RulesPack.Load("{ not json"));
    }
}
