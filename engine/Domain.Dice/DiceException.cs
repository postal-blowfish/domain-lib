using System;

namespace Domain.Dice;

/// <summary>A roll that cannot be parsed, validated or evaluated. The message is meant for the user.</summary>
public sealed class DiceException : Exception
{
    public DiceException(string message) : base(message) { }
}
