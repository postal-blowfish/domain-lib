using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Domain.Rules;

/// <summary>
/// A saved character. Only choices and current values are stored; maxes, recharge and tier are
/// always calculated from the rules pack (see <see cref="CharacterSheet"/>).
/// </summary>
public sealed class Character
{
    public string Name { get; set; } = "";
    /// <summary>The rules pack that built this character.</summary>
    public RulesRef Rules { get; set; } = new();
    public int Level { get; set; } = 1;
    public SpeciesData Species { get; set; } = new();
    public Dictionary<string, int> Domains { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> Attributes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<SkillEntry> Skills { get; set; } = new();
    /// <summary>Current pool and track values (Stamina, Mana, Faith, Vitality, Clarity, Sanity). Missing ones start full.</summary>
    public Dictionary<string, int> Current { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<Modifier> Modifiers { get; set; } = new();

    // Placeholders: typed references only, no condition, feature or class objects yet.
    public List<ClassRef> Classes { get; set; } = new();
    public List<ConditionRef> Conditions { get; set; } = new();
    public List<FeatureRef> Features { get; set; } = new();
    public List<RacialFeatureRef> RacialFeatures { get; set; } = new();

    public static Character Load(string json)
    {
        Character? c;
        try
        {
            c = JsonSerializer.Deserialize<Character>(json, RulesPack.JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new RulesException($"Character is not valid JSON: {ex.Message}");
        }
        if (c == null)
            throw new RulesException("Character is empty.");
        // Deserialized dictionaries are case-sensitive; rebuild them case-insensitive.
        c.Domains = new Dictionary<string, int>(c.Domains, StringComparer.OrdinalIgnoreCase);
        c.Attributes = new Dictionary<string, int>(c.Attributes, StringComparer.OrdinalIgnoreCase);
        c.Current = new Dictionary<string, int>(c.Current, StringComparer.OrdinalIgnoreCase);
        c.Species.PoolBase = new Dictionary<string, int>(c.Species.PoolBase, StringComparer.OrdinalIgnoreCase);
        c.Species.TrackBase = new Dictionary<string, int>(c.Species.TrackBase, StringComparer.OrdinalIgnoreCase);
        return c;
    }

    public string ToJson() => JsonSerializer.Serialize(this, RulesPack.JsonOptions);
}

public sealed class RulesRef
{
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
}

/// <summary>Species numbers. Placeholder until species content is written.</summary>
public sealed class SpeciesData
{
    public string Name { get; set; } = "";
    /// <summary>Base for each pool's max (about 12-24, provisional).</summary>
    public Dictionary<string, int> PoolBase { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Base for each domain track's max.</summary>
    public Dictionary<string, int> TrackBase { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class SkillEntry
{
    public string Name { get; set; } = "";
    public int Rank { get; set; }
}

/// <summary>
/// A flat bonus from a race, class, item or effect. Target is "&lt;Pool or Track&gt;.max" or "&lt;Pool&gt;.recharge",
/// e.g. "Stamina.recharge". Bonuses are added, never multiplied.
/// </summary>
public sealed class Modifier
{
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public int Amount { get; set; }
}

public sealed record ClassRef(string Id);
public sealed record ConditionRef(string Id);
public sealed record FeatureRef(string Id);
public sealed record RacialFeatureRef(string Id);
