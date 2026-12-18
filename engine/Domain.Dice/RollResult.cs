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
/// <param name="Detail">The roll with every die shown, e.g. "&lt;13&gt; + &lt;11&gt; + TAL=4".</param>
/// <param name="Total">The roll's final number.</param>
/// <param name="Target">The target's final number, or null when no "|" target was given.</param>
/// <param name="TargetDetail">The target's working, e.g. "DT=30 + 5" or "34"; null when there is no target.</param>
/// <param name="Outcome">Null when there is no target.</param>
public sealed record RollResult(string Input, string Detail, int Total, int? Target, string? TargetDetail, RollOutcome? Outcome);
