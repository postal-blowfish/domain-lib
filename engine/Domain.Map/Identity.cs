namespace Domain.Map;

/// <summary>The part someone plays at the table. Only the GM exists in practice for now.</summary>
public enum Role
{
    GM,
    Player,
    Observer,
}

/// <summary>
/// Who this copy of the app is acting as: a role and, for players, a team. The UI asks the encounter what
/// this identity may see and do before it shows or offers anything. For now the app always acts as the GM;
/// rules for what the other roles may see and do come later, and then roles can be switched to test them.
/// </summary>
public sealed record Identity(Role Role, string? Team = null)
{
    public static Identity GM { get; } = new(Role.GM);
}
