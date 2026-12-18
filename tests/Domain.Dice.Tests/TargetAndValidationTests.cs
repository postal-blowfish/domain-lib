using Domain.Dice;

namespace Domain.Dice.Tests;

public class TargetAndValidationTests
{
    private static readonly DiceSettings Div = new() { AllowDivision = true };

    [Fact]
    public void Target_can_use_symbols_and_operators()
    {
        var engine = new DiceEngine(new FixedRoller(13, 11));
        engine.Symbols.Set("TAL", 4);
        engine.Symbols.Set("DT", 30);

        var result = engine.Roll("2d20+TAL | DT+5");

        Assert.Equal(28, result.Total);
        Assert.Equal(35, result.Target);
        Assert.Equal(RollOutcome.Failure, result.Outcome);
        Assert.Equal("<13> + <11> + TAL=4 = 28 | DT=30 + 5 = 35 = FAIL", RollFormatter.FormatFull(result));
        Assert.Equal("28 (FAIL)", RollFormatter.FormatSimple(result));
    }

    [Fact]
    public void Contested_roll_rolls_both_sides_left_first()
    {
        var roller = new FixedRoller(13, 11, 20);
        var engine = new DiceEngine(roller);
        engine.Symbols.Set("TAL", 4);
        engine.Symbols.Set("DEF", 2);

        var result = engine.Roll("2d20+TAL | 1d20+DEF");

        Assert.Equal(new[] { (2, 20), (1, 20) }, roller.Requests);
        Assert.Equal(RollOutcome.Success, result.Outcome); // 28 >= 22
        Assert.Equal("<13> + <11> + TAL=4 = 28 | <20> + DEF=2 = 22 = SUCCESS", RollFormatter.FormatFull(result));
    }

    [Fact]
    public void Target_side_is_as_flexible_as_the_roll()
    {
        var engine = new DiceEngine(new FixedRoller(10, 3), Div);
        engine.Symbols.Set("DT", 7);
        var result = engine.Roll("d20 | (DT + 1d4) * 2 / 3");
        Assert.Equal(6, result.Target); // (7 + 3) * 2 / 3 = 20 / 3 = 6 (rounded down)
        Assert.Equal(RollOutcome.Success, result.Outcome);
        Assert.Equal("<10> = 10 | (DT=7 + <3>) * 2 / 3 = 6 = SUCCESS", RollFormatter.FormatFull(result));
    }

    [Fact]
    public void Equal_totals_succeed_in_a_contest()
    {
        var result = new DiceEngine(new FixedRoller(9, 9)).Roll("d20 | d20");
        Assert.Equal(RollOutcome.Success, result.Outcome);
    }

    [Theory]
    [InlineData(ValidationMode.Loose, "2d20 | DT")]            // unknown symbol on the target side
    [InlineData(ValidationMode.Loose, "2d20+STR | 5")]         // unknown symbol on the roll side
    [InlineData(ValidationMode.Loose, "2d20 | 1d4 +")]         // broken target syntax
    [InlineData(ValidationMode.Loose, "2d20 + | 5")]           // broken roll syntax
    [InlineData(ValidationMode.Loose, "2d20 | 100d6")]         // bad dice in target
    [InlineData(ValidationMode.Strict, "2d20 | 1d7")]          // strict dice in target
    [InlineData(ValidationMode.Loose, "2d20 | 5/0")]           // constant division by zero in target
    [InlineData(ValidationMode.Loose, "2d20 / (TAL - 4)")]     // symbol divisor that comes to zero
    [InlineData(ValidationMode.Loose, "2d20 | 5 | 6")]         // two pipes
    [InlineData(ValidationMode.Loose, "| 5")]                  // nothing to roll
    [InlineData(ValidationMode.Loose, "2d20 |")]               // empty target
    [InlineData(ValidationMode.Loose, "2d20 | 1 = 1")]         // no equals or conditionals
    [InlineData(ValidationMode.Loose, "2d20 | 1 > 1")]
    public void Nothing_is_rolled_when_any_part_is_invalid(ValidationMode mode, string input)
    {
        var roller = new FixedRoller(); // throws if asked for a value
        var engine = new DiceEngine(roller, new DiceSettings { Validation = mode, AllowDivision = true });
        engine.Symbols.Set("TAL", 4);

        Assert.Throws<DiceException>(() => engine.Roll(input));
        Assert.Empty(roller.Requests);
    }

    [Fact]
    public void Dice_divisor_that_rolls_zero_is_still_reported()
    {
        // Can't be known before rolling, so it fails after: an error, never a crash or a result.
        var ex = Assert.Throws<DiceException>(() => new DiceEngine(new FixedRoller(2, 2), Div).Roll("5/(1d4-1d4)"));
        Assert.Contains("zero", ex.Message);
    }

    [Theory]
    [InlineData("d")]
    [InlineData("D")]
    [InlineData("d6")]
    [InlineData("D20")]
    [InlineData("d6x")]
    [InlineData("d0")]
    [InlineData("3d4")]
    [InlineData("d%")]
    [InlineData("2d20+1")]
    [InlineData("TAL|TN")]
    [InlineData("a-b")]
    [InlineData("a*b")]
    [InlineData("a/b")]
    [InlineData("(A)")]
    [InlineData("A B")]
    [InlineData("5")]
    [InlineData("")]
    public void Names_that_look_like_dice_or_operators_are_refused(string name)
    {
        Assert.False(SymbolTable.IsValidName(name));
        Assert.Throws<DiceException>(() => new SymbolTable().Set(name, 1));
    }

    [Theory]
    [InlineData("TAL")]
    [InlineData("DEF")]
    [InlineData("DT")]
    [InlineData("dex")]
    [InlineData("Dex2")]
    [InlineData("_x")]
    [InlineData("skill_rank")]
    public void Ordinary_names_are_accepted(string name)
    {
        Assert.True(SymbolTable.IsValidName(name));
    }

    [Theory]
    [InlineData("4", 4)]
    [InlineData("-2", -2)]
    [InlineData("+3", 3)]
    [InlineData("0", 0)]
    public void Set_accepts_whole_numbers_including_negatives(string text, int expected)
    {
        var symbols = new SymbolTable();
        symbols.Set("TAL", text);
        Assert.True(symbols.TryGet("tal", out int value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("1d4")]
    [InlineData("TN")]
    [InlineData("|")]
    [InlineData("--1")]
    [InlineData("4+1")]
    [InlineData("")]
    [InlineData("99999999999")]
    public void Set_refuses_anything_but_a_whole_number(string text)
    {
        var symbols = new SymbolTable();
        Assert.Throws<DiceException>(() => symbols.Set("TAL", text));
        Assert.False(symbols.TryGet("TAL", out _));
    }

    [Fact]
    public void Truncate_rounds_negatives_down()
    {
        Assert.Equal(-4, new DiceEngine(settings: Div).Roll("-7/2").Total);
        Assert.Equal(-3, new DiceEngine(settings: new DiceSettings { Division = DivisionMode.Round, AllowDivision = true }).Roll("-7/2").Total);
    }

    [Fact]
    public void Unicode_times_and_divide_are_accepted()
    {
        Assert.Equal(12, new DiceEngine().Roll("3 \u00D7 4").Total);
        Assert.Equal(3, new DiceEngine(settings: Div).Roll("7 \u00F7 2").Total);
    }
}
