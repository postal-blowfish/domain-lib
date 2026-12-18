using System;

namespace Domain.Rules;

/// <summary>A rules pack or character that is malformed or breaks the rules. The message is meant for the user.</summary>
public sealed class RulesException : Exception
{
    public RulesException(string message) : base(message) { }
}
