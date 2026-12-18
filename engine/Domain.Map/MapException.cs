using System;

namespace Domain.Map;

/// <summary>A map file that is malformed, or a map change that isn't allowed. The message is meant for the user.</summary>
public sealed class MapException : Exception
{
    public MapException(string message) : base(message) { }
}
