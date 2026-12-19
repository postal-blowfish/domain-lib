namespace Domain.Map;

/// <summary>
/// A token in an encounter: a permanent <see cref="Id"/> (see <see cref="Ids"/>), the name shown to people,
/// its movement value (cells per turn), its team (none yet) and the name of its picture, which the UI loads.
/// </summary>
public sealed record Token(string Id, string Name, int Speed, string? Team = null, string? Image = null);
