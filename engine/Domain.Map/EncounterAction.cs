namespace Domain.Map;

/// <summary>
/// A request to change an encounter. The UI builds one and hands it to <see cref="Encounter.Apply"/>, which
/// checks it and applies it or turns it down; nothing else changes the encounter. Later the same objects can
/// be locked in before they're committed, or sent to another machine.
/// </summary>
public abstract record EncounterAction;

/// <summary>Move a token to a cell in its reach this turn, along the cheapest way there.</summary>
public sealed record MoveToken(string TokenId, HexCoord To) : EncounterAction;

/// <summary>Start a new round: everyone's movement spent and challenging count go back to 0.</summary>
public sealed record StartNewRound : EncounterAction;

/// <summary>
/// What became of an action: applied, or turned down with the reason. A move that was applied carries the
/// step taken (path and cost).
/// </summary>
public sealed record ActionResult(bool Applied, string? Reason = null, ReachCell? Step = null)
{
    public static ActionResult Refused(string reason) => new(false, reason);
}
