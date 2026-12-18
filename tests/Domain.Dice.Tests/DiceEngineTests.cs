using Domain.Dice;

namespace Domain.Dice.Tests;

public class DiceEngineTests
{
    private static readonly DiceSettings Div = new() { AllowDivision = true };

    private static DiceEngine Engine(params int[] rolls) => new(new FixedRoller(rolls));

    private static DiceEngine Engine(DiceSettings settings, params int[] rolls) => new(new FixedRoller(rolls), settings);

    [Fact]
    public void Full_output_matches_spec_example()
    {
        var engine = Engine(13, 11);
        engine.Symbols.Set("TAL", 4);

        var result = engine.Roll("2d20+TAL | 34");

        Assert.Equal(28, result.Total);
        Assert.Equal(RollOutcome.Failure, result.Outcome);
        Assert.Equal("<13> + <11> + TAL=4 = 28 | 34 = FAIL", RollFormatter.FormatFull(result));
        Assert.Equal("28 (FAIL)", RollFormatter.FormatSimple(result));
    }

    [Fact]
    public void Without_target_there_is_no_outcome()
    {
        var result = Engine(13, 11).Roll("2d20+4");

        Assert.Null(result.Target);
        Assert.Null(result.Outcome);
        Assert.Equal("28", RollFormatter.FormatSimple(result));
        Assert.Equal("<13> + <11> + 4 = 28", RollFormatter.FormatFull(result));
    }

    [Theory]
    [InlineData(34, RollOutcome.Success)] // equal to target succeeds
    [InlineData(33, RollOutcome.Success)]
    [InlineData(35, RollOutcome.Failure)]
    public void Success_is_total_at_or_above_target(int target, RollOutcome expected)
    {
        var result = Engine(20, 14).Roll($"2d20 | {target}");
        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public void Parentheses_and_precedence()
    {
        var result = Engine(7, 3).Roll("1d12+(1d4*5)");
        Assert.Equal(22, result.Total);
        Assert.Equal("<7> + (<3> * 5) = 22", RollFormatter.FormatFull(result));

        Assert.Equal(14, Engine().Roll("2+3*4").Total);
        Assert.Equal(20, Engine().Roll("(2+3)*4").Total);
        Assert.Equal(-2, Engine().Roll("1-(2+1)").Total);
        Assert.Equal(-1, Engine().Roll("-3+2").Total);
    }

    [Fact]
    public void Multi_die_terms_are_bracketed_where_needed()
    {
        Assert.Equal("(<3> + <4>) * 2 = 14", RollFormatter.FormatFull(Engine(3, 4).Roll("2d6*2")));
        Assert.Equal("10 - (<3> + <4>) = 3", RollFormatter.FormatFull(Engine(3, 4).Roll("10-2d6")));
    }

    [Fact]
    public void Dice_without_count_roll_one_die()
    {
        var roller = new FixedRoller(3);
        var result = new DiceEngine(roller).Roll("d4");
        Assert.Equal(3, result.Total);
        Assert.Equal((1, 4), roller.Requests.Single());
    }

    [Theory]
    [InlineData(DivisionMode.Truncate, "7/2", 3)]
    [InlineData(DivisionMode.Round, "7/2", 4)]
    [InlineData(DivisionMode.Truncate, "1/2", 0)]
    [InlineData(DivisionMode.Round, "1/2", 1)]
    [InlineData(DivisionMode.Round, "7/3", 2)]
    [InlineData(DivisionMode.Round, "8/3", 3)]
    [InlineData(DivisionMode.Truncate, "8/3", 2)]
    public void Division_modes(DivisionMode mode, string expression, int expected)
    {
        var engine = Engine(new DiceSettings { Division = mode, AllowDivision = true });
        Assert.Equal(expected, engine.Roll(expression).Total);
    }

    [Fact]
    public void Division_by_zero_is_reported()
    {
        var ex = Assert.Throws<DiceException>(() => Engine(Div).Roll("5/(2-2)"));
        Assert.Contains("zero", ex.Message);
    }

    [Theory]
    [InlineData("1d99")]
    [InlineData("99d1")]
    [InlineData("d7")]
    public void Loose_accepts_1_to_99(string expression)
    {
        var settings = new DiceSettings { Validation = ValidationMode.Loose };
        var engine = new DiceEngine(new RandomDiceRoller(1), settings);
        engine.Roll(expression);
    }

    [Theory]
    [InlineData(ValidationMode.Loose, "100d6")]
    [InlineData(ValidationMode.Loose, "0d6")]
    [InlineData(ValidationMode.Loose, "1d100")]
    [InlineData(ValidationMode.Loose, "1d0")]
    [InlineData(ValidationMode.Strict, "100d6")]
    [InlineData(ValidationMode.Strict, "d7")]
    [InlineData(ValidationMode.Strict, "d100")]
    [InlineData(ValidationMode.Strict, "d1")]
    public void Out_of_range_dice_are_rejected(ValidationMode mode, string expression)
    {
        var engine = Engine(new DiceSettings { Validation = mode });
        Assert.Throws<DiceException>(() => engine.Roll(expression));
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(6)]
    [InlineData(8)] [InlineData(10)] [InlineData(12)] [InlineData(20)]
    public void Strict_accepts_standard_dice(int faces)
    {
        var engine = new DiceEngine(new RandomDiceRoller(1), new DiceSettings { Validation = ValidationMode.Strict });
        var total = engine.Roll($"99d{faces}").Total;
        Assert.InRange(total, 99, 99 * faces);
    }

    [Theory]
    [InlineData(ValidationMode.Loose, "d%")]
    [InlineData(ValidationMode.Strict, "d%")]
    [InlineData(ValidationMode.Strict, "3d%")]
    [InlineData(ValidationMode.Strict, "500d%")]
    public void Percentile_always_rolls_one_d100(ValidationMode mode, string expression)
    {
        var roller = new FixedRoller(57);
        var engine = new DiceEngine(roller, new DiceSettings { Validation = mode });

        var result = engine.Roll(expression + "+5");

        Assert.Equal((1, 100), roller.Requests.Single());
        Assert.Equal(62, result.Total);
        Assert.Equal("<57> + 5 = 62", RollFormatter.FormatFull(result));
    }

    [Fact]
    public void Symbols_are_case_insensitive_and_unknown_ones_fail()
    {
        var engine = Engine(10);
        engine.Symbols.Set("tal", 4);
        Assert.Equal("<10> + TAL=4 = 14", RollFormatter.FormatFull(engine.Roll("d20 + Tal")));

        // Unknown symbols are caught before anything is rolled.
        var roller = new FixedRoller();
        var ex = Assert.Throws<DiceException>(() => new DiceEngine(roller).Roll("d20+STR"));
        Assert.Contains("STR", ex.Message);
        Assert.Empty(roller.Requests);
    }

    [Theory]
    [InlineData("d6")]
    [InlineData("D20")]
    [InlineData("d")]
    [InlineData("2TAL")]
    [InlineData("")]
    public void Invalid_symbol_names_are_rejected(string name)
    {
        Assert.Throws<DiceException>(() => new SymbolTable().Set(name, 1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2d20+")]
    [InlineData("(1d4")]
    [InlineData("1d4)")]
    [InlineData("()")]
    [InlineData("3TAL")]
    [InlineData("2(1d4)")]
    [InlineData("d20x")]
    [InlineData("2d20 |")]
    [InlineData("2d20 | high")]
    [InlineData("2d20 | 3 | 4")]
    [InlineData("2d20 & 4")]
    [InlineData("99999999999")]
    public void Syntax_errors_throw_dice_exception(string input)
    {
        Assert.Throws<DiceException>(() => Engine(1, 1, 1).Roll(input));
    }

    [Fact]
    public void Same_seed_gives_same_rolls()
    {
        var a = new RandomDiceRoller(42);
        var b = new RandomDiceRoller(42);
        Assert.Equal(a.Roll(20, 20), b.Roll(20, 20));

        a.Reseed(7);
        var b2 = new RandomDiceRoller(7);
        Assert.Equal(a.Roll(10, 6), b2.Roll(10, 6));
    }

    [Fact]
    public void Random_rolls_cover_the_full_range()
    {
        var rolls = new RandomDiceRoller(123).Roll(99, 4);
        Assert.All(rolls, r => Assert.InRange(r, 1, 4));
        Assert.Equal(new[] { 1, 2, 3, 4 }, rolls.Distinct().OrderBy(r => r));
    }
}
