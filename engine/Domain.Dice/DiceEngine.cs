namespace Domain.Dice;

/// <summary>
/// Front door to the dice system: parse the text (holding any target aside), roll the expression,
/// then judge the total against the target.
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
        var parsed = RollParser.Parse(input, Settings.Validation);
        var (total, detail) = ExpressionEvaluator.Evaluate(parsed.Expression, _roller, Symbols, Settings.Division);
        RollOutcome? outcome = parsed.Target is int target ? Judge(total, target) : null;
        return new RollResult(input.Trim(), detail, total, parsed.Target, outcome);
    }

    /// <summary>Success when the total meets or beats the target.</summary>
    public static RollOutcome Judge(int total, int target) =>
        total >= target ? RollOutcome.Success : RollOutcome.Failure;
}
