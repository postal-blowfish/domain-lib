using Domain.Rules;

namespace Domain.Rules.Tests;

public class DamageTests
{
    private static RulesPack Rules => TestData.Rules();

    [Fact]
    public void Damage_comes_off_the_pool_first()
    {
        var c = TestData.Sample();
        Characters.ApplyDamage(Rules, c, "stamina", 5);
        Assert.Equal(11, c.Current["Stamina"]);
        Assert.Equal(6, c.Current["Vitality"]);
    }

    [Fact]
    public void Damage_past_an_empty_pool_breaks_through_to_the_track()
    {
        var c = TestData.Sample();
        var text = Characters.ApplyDamage(Rules, c, "Stamina", 20);
        Assert.Equal(0, c.Current["Stamina"]);
        Assert.Equal(5, c.Current["Vitality"]); // breakthrough costs 1, whatever the overflow
        Assert.Contains("broke through", text);
    }

    [Fact]
    public void Exactly_emptying_the_pool_does_not_break_through()
    {
        var c = TestData.Sample();
        Characters.ApplyDamage(Rules, c, "Stamina", 16);
        Assert.Equal(0, c.Current["Stamina"]);
        Assert.Equal(6, c.Current["Vitality"]);
    }

    [Fact]
    public void Track_damage_can_go_below_zero()
    {
        var c = TestData.Sample();
        var text = Characters.ApplyDamage(Rules, c, "Sanity", 6);
        Assert.Equal(-2, c.Current["Sanity"]);
        Assert.Contains("Down", text);
    }

    [Fact]
    public void Negative_damage_restores_up_to_max()
    {
        var c = TestData.Sample();
        Characters.ApplyDamage(Rules, c, "Mana", 10);
        Characters.ApplyDamage(Rules, c, "Mana", -100);
        Assert.Equal(15, c.Current["Mana"]);
    }

    [Fact]
    public void Unknown_resource_is_refused()
    {
        Assert.Throws<RulesException>(() => Characters.ApplyDamage(Rules, TestData.Sample(), "Luck", 1));
    }
}
