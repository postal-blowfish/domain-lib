namespace Domain.Dice;

/// <summary>
/// Result of holding a total against a target. Its own type rather than a bool so that
/// further tiers (e.g. messy, expert, super success) can be added without changing callers.
/// </summary>
public enum RollOutcome
{
    Failure,
    Success,
}

/// <param name="Input">The text that was rolled.</param>
/// <param name="Detail">The expression with every die shown, e.g. "&lt;13&gt; + &lt;11&gt; + TAL=4".</param>
/// <param name="Total">The final number.</param>
/// <param name="Target">The target after "|", or null when none was given.</param>
/// <param name="Outcome">Null when there is no target.</param>
public sealed record RollResult(string Input, string Detail, int Total, int? Target, RollOutcome? Outcome);
