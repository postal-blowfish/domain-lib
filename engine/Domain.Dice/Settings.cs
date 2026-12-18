namespace Domain.Dice;

/// <summary>How integer division resolves fractions.</summary>
public enum DivisionMode
{
    /// <summary>Round down (default): 7/2 = 3, 1/2 = 0.</summary>
    Truncate,
    /// <summary>Round to nearest, .5 rounds up: 7/2 = 4, 5/2 = 3.</summary>
    Round,
}

/// <summary>How strictly dice terms are checked.</summary>
public enum ValidationMode
{
    /// <summary>1-99 dice, 1-99 faces.</summary>
    Loose,
    /// <summary>1-99 dice, faces must be d2, d3, d4, d6, d8, d10, d12 or d20.</summary>
    Strict,
}

/// <summary>How a roll result is written out.</summary>
public enum OutputMode
{
    /// <summary>"28" or "28 (FAIL)".</summary>
    Simple,
    /// <summary>"&lt;13&gt; + &lt;11&gt; + TAL=4 = 28 | 34 = FAIL".</summary>
    Full,
}

public sealed record DiceSettings
{
    public DivisionMode Division { get; init; } = DivisionMode.Truncate;
    public ValidationMode Validation { get; init; } = ValidationMode.Loose;

    /// <summary>
    /// Division ("/" or "÷") is turned off until there's a rules reason for it: a divisor with dice
    /// can roll zero, which can't be caught before rolling. When false, any division is refused
    /// before anything is rolled. The parsing, evaluation and <see cref="Division"/> rounding are
    /// kept and tested so it can be switched back on.
    /// </summary>
    public bool AllowDivision { get; init; } = false;
}
