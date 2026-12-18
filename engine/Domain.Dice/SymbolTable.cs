using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Domain.Dice;

/// <summary>Named values such as TAL used in roll expressions. Names are case-insensitive and stored upper-case.</summary>
public sealed class SymbolTable
{
    private static readonly Regex NamePattern = new("^[A-Za-z_][A-Za-z0-9_]*$");
    private static readonly Regex DicePattern = new("^[dD][0-9]*$");

    private readonly Dictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

    public void Set(string name, int value)
    {
        if (!IsValidName(name))
            throw new DiceException($"'{name}' can't be a symbol name. Use letters, digits and _, starting with a letter, and not dice like d6.");
        _values[name.ToUpperInvariant()] = value;
    }

    public bool TryGet(string name, out int value) => _values.TryGetValue(name, out value);

    public bool Remove(string name) => _values.Remove(name);

    public void Clear() => _values.Clear();

    /// <summary>All symbols, sorted by name.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> All =>
        _values.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();

    public static bool IsValidName(string name) =>
        !string.IsNullOrEmpty(name) && NamePattern.IsMatch(name) && !DicePattern.IsMatch(name);
}
