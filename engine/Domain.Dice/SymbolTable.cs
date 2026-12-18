using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Domain.Dice;

/// <summary>Named values such as TAL used in roll expressions. Names are case-insensitive and stored upper-case.</summary>
public sealed class SymbolTable
{
    // Letters, digits and _, starting with a letter or _. This alone rules out operators, |, %, digits first (3d4).
    private static readonly Regex NamePattern = new("^[A-Za-z_][A-Za-z0-9_]*$");
    // Anything the parser would read as dice: "d", or d followed by a digit (d6, D20, d6x).
    private static readonly Regex DiceLikePattern = new("^[dD]([0-9].*)?$");

    private readonly Dictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

    public void Set(string name, int value)
    {
        if (!IsValidName(name))
            throw new DiceException($"'{name}' can't be a symbol name. Use letters, digits and _, starting with a letter, and nothing that looks like dice (d6, 3d4, d%).");
        _values[name.ToUpperInvariant()] = value;
    }

    /// <summary>Sets a symbol from text, e.g. a /set command. The value must be a whole number; negatives are allowed.</summary>
    public void Set(string name, string valueText)
    {
        if (!TryParseValue(valueText, out int value))
            throw new DiceException($"'{valueText}' is not a whole number.");
        Set(name, value);
    }

    /// <summary>Accepts optional leading '-' (or '+') and digits only: "4", "-2". Refuses "1.5", "1d4", "TN", "".</summary>
    public static bool TryParseValue(string text, out int value) =>
        int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture, out value);

    public bool TryGet(string name, out int value) => _values.TryGetValue(name, out value);

    public bool Remove(string name) => _values.Remove(name);

    public void Clear() => _values.Clear();

    /// <summary>All symbols, sorted by name.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> All =>
        _values.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();

    public static bool IsValidName(string name) =>
        !string.IsNullOrEmpty(name) && NamePattern.IsMatch(name) && !DiceLikePattern.IsMatch(name);
}
