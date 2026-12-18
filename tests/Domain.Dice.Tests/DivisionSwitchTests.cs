using Domain.Dice;

namespace Domain.Dice.Tests;

public class DivisionSwitchTests
{
    [Fact]
    public void Division_is_off_by_default()
    {
        Assert.False(new DiceSettings().AllowDivision);
    }

    [Theory]
    [InlineData("8/2")]
    [InlineData("8 \u00F7 2")]
    [InlineData("1d20 + (TAL / 2)")]
    [InlineData("2d20 | DT/2")]
    [InlineData("2d20 | 1d20/2")]
    [InlineData("5/(1d4-1d4)")]
    public void Division_is_refused_when_off_and_nothing_is_rolled(string input)
    {
        var roller = new FixedRoller(); // throws if asked for a value
        var engine = new DiceEngine(roller);
        engine.Symbols.Set("TAL", 4);
        engine.Symbols.Set("DT", 30);

        var ex = Assert.Throws<DiceException>(() => engine.Roll(input));
        Assert.Equal("Division is turned off.", ex.Message);
        Assert.Empty(roller.Requests);
    }

    [Fact]
    public void Division_works_when_switched_on()
    {
        var engine = new DiceEngine(new FixedRoller(), new DiceSettings { AllowDivision = true });
        Assert.Equal(4, engine.Roll("8/2").Total);
    }
}
