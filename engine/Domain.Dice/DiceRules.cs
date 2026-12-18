using System.Collections.Generic;

namespace Domain.Dice;

/// <summary>Validation limits for dice terms.</summary>
public static class DiceRules
{
    public const int MinDice = 1;
    public const int MaxDice = 99;
    public const int MinFaces = 1;
    public const int MaxFaces = 99;

    /// <summary>Faces allowed in strict mode. d% is handled separately and is always allowed.</summary>
    public static readonly IReadOnlyList<int> StandardFaces = new[] { 2, 3, 4, 6, 8, 10, 12, 20 };

    public static void Validate(int count, int faces, ValidationMode mode)
    {
        if (count < MinDice || count > MaxDice)
            throw new DiceException($"Number of dice must be {MinDice}-{MaxDice} (got {count}).");

        if (mode == ValidationMode.Strict)
        {
            if (!((IList<int>)StandardFaces).Contains(faces))
                throw new DiceException($"d{faces} is not allowed in strict mode. Use d2, d3, d4, d6, d8, d10, d12, d20 or d%.");
        }
        else if (faces < MinFaces || faces > MaxFaces)
        {
            throw new DiceException($"Dice faces must be {MinFaces}-{MaxFaces} (got d{faces}). Use d% for 1d100.");
        }
    }
}
