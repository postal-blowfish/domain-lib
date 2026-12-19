using Domain.Map;

namespace DomainLib.Play;

/// <summary>
/// Who this copy of the app is acting as. The UI asks the encounter what this identity may see and do
/// (<see cref="Encounter.CanSee"/>, <see cref="Encounter.CanDo"/>) and passes it with every action. Always
/// the GM for now; later it can be switched to test the rules for other roles.
/// </summary>
public static class LocalSeat
{
    public static Identity Identity { get; set; } = Identity.GM;
}
