namespace Domain.Dice;

/// <summary>Writes a <see cref="RollResult"/> as text for the log.</summary>
public static class RollFormatter
{
    public static string Format(RollResult result, OutputMode mode) =>
        mode == OutputMode.Full ? FormatFull(result) : FormatSimple(result);

    /// <summary>"28" or "28 (FAIL)".</summary>
    public static string FormatSimple(RollResult r) =>
        r.Outcome is RollOutcome o ? $"{r.Total} ({OutcomeText(o)})" : r.Total.ToString();

    /// <summary>
    /// "&lt;13&gt; + &lt;11&gt; + TAL=4 = 28 | 34 = FAIL". When the target has working of its own
    /// it is shown too: "... = 28 | DT=30 + 5 = 35 = FAIL".
    /// </summary>
    public static string FormatFull(RollResult r)
    {
        string text = $"{r.Detail} = {r.Total}";
        if (r.Target is int target && r.Outcome is RollOutcome o)
        {
            string targetText = r.TargetDetail is string d && d != target.ToString() ? $"{d} = {target}" : target.ToString();
            text += $" | {targetText} = {OutcomeText(o)}";
        }
        return text;
    }

    public static string OutcomeText(RollOutcome outcome) => outcome switch
    {
        RollOutcome.Success => "SUCCESS",
        _ => "FAIL",
    };
}
