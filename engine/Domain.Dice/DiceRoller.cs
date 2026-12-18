using System;
using System.Collections.Generic;

namespace Domain.Dice;

/// <summary>Generates numbers only. Knows nothing about expressions, targets or outcomes.</summary>
public interface IDiceRoller
{
    /// <summary>Rolls <paramref name="count"/> dice of <paramref name="faces"/> faces, each 1..faces.</summary>
    IReadOnlyList<int> Roll(int count, int faces);
}

/// <summary>Seedable roller backed by <see cref="System.Random"/>. The same seed gives the same sequence.</summary>
public sealed class RandomDiceRoller : IDiceRoller
{
    private Random _random;

    public RandomDiceRoller(int? seed = null)
    {
        _random = seed is int s ? new Random(s) : new Random();
    }

    public void Reseed(int seed) => _random = new Random(seed);

    public IReadOnlyList<int> Roll(int count, int faces)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        if (faces < 1) throw new ArgumentOutOfRangeException(nameof(faces));
        var results = new int[count];
        for (int i = 0; i < count; i++)
            results[i] = _random.Next(1, faces + 1);
        return results;
    }
}
