namespace Domain.Dice;

/// <summary>
/// Front door to the dice system: parse the text (holding any target aside), validate both sides,
/// roll the expression, resolve the target, then judge one against the other.
/// Nothing is rolled unless the whole input is valid.
/// </summary>
public sealed class DiceEngine
{
    private readonly IDiceRoller _roller;

    public DiceEngine(IDiceRoller? roller = null, DiceSettings? settings = null)
    {
        _roller = roller ?? new RandomDiceRoller();
        Settings = settings ?? new DiceSettings();
    }

    public DiceSettings Settings { get; set; }

    public SymbolTable Symbols { get; } = new();

    public IDiceRoller Roller => _roller;

    /// <summary>Parses and rolls <paramref name="input"/>. Throws <see cref="DiceException"/> with a user-facing message on bad input.</summary>
    public RollResult Roll(string input)
    {
        var division = Settings.Division;
        var parsed = RollParser.Parse(input, Settings.Validation);

        ExpressionEvaluator.Validate(parsed.Expression, Symbols, division);
        if (parsed.Target is Expr targetExpr)
            ExpressionEvaluator.Validate(targetExpr, Symbols, division);

        var (total, detail) = ExpressionEvaluator.EvaluateValidated(parsed.Expression, _roller, Symbols, division);
        if (parsed.Target is not Expr t)
            return new RollResult(input.Trim(), detail, total, null, null, null);

        var (target, targetDetail) = ExpressionEvaluator.EvaluateValidated(t, _roller, Symbols, division);
        return new RollResult(input.Trim(), detail, total, target, targetDetail, Judge(total, target));
    }

    /// <summary>Success when the total meets or beats the target.</summary>
    public static RollOutcome Judge(int total, int target) =>
        total >= target ? RollOutcome.Success : RollOutcome.Failure;
}
