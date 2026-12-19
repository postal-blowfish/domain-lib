namespace Domain.Map;

/// <summary>
/// A map-wide mechanic (placeholder): a rule that applies to the whole map, such as darkness or low gravity.
/// Nothing reads these yet; map files can carry them so the format has room for them.
/// </summary>
public sealed record MapMechanic(string Id, string? Note = null);
