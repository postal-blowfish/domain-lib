using Domain.Dice;

namespace Domain.Dice.Tests;

/// <summary>Returns preset values in order and records every request, so tests can check what was rolled.</summary>
internal sealed class FixedRoller : IDiceRoller
{
    private readonly Queue<int> _values;
    public List<(int Count, int Faces)> Requests { get; } = new();

    public FixedRoller(params int[] values) => _values = new Queue<int>(values);

    public IReadOnlyList<int> Roll(int count, int faces)
    {
        Requests.Add((count, faces));
        var results = new int[count];
        for (int i = 0; i < count; i++) results[i] = _values.Dequeue();
        return results;
    }
}
