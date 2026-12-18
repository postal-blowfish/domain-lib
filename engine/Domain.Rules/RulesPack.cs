using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domain.Rules;

/// <summary>
/// The versioned rules data: dice, domains, rungs, formulas, outcome thresholds and character creation numbers.
/// Loaded from JSON at runtime, so errata and tuning ship as data changes, not code changes.
/// </summary>
public sealed class RulesPack
{
    public string Id { get; init; } = "";
    public string Version { get; init; } = "";
    public string Status { get; init; } = "";
    public string Source { get; init; } = "";
    public DiceRules Dice { get; init; } = new();
    public List<DomainRules> Domains { get; init; } = new();
    public List<SkillRank> SkillRanks { get; init; } = new();
    public List<Rung> Rungs { get; init; } = new();
    public LevelRules Levels { get; init; } = new();
    public FormulaTexts Formulas { get; init; } = new();
    public OutcomeRules Outcomes { get; init; } = new();
    public DamageRules Damage { get; init; } = new();
    public CreationRules CharacterCreation { get; init; } = new();

    // Parsed formulas, filled in by Load.
    [JsonIgnore] public Formula RollBonus { get; private set; } = null!;
    [JsonIgnore] public Formula PoolMax { get; private set; } = null!;
    [JsonIgnore] public Formula Recharge { get; private set; } = null!;
    [JsonIgnore] public Formula TrackMax { get; private set; } = null!;

    /// <summary>Names each formula may use.</summary>
    public static class Names
    {
        public const string Attribute = "ATTRIBUTE", Rank = "RANK", SpeciesBase = "SPECIES_BASE",
            Tier = "TIER", Domain = "DOMAIN", Level = "LEVEL", Bonus = "BONUS";
    }

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public static RulesPack Load(string json)
    {
        RulesPack? pack;
        try
        {
            pack = JsonSerializer.Deserialize<RulesPack>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new RulesException($"Rules pack is not valid JSON: {ex.Message}");
        }
        if (pack == null)
            throw new RulesException("Rules pack is empty.");
        pack.Validate();
        return pack;
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new RulesException("Rules pack needs an id.");
        if (string.IsNullOrWhiteSpace(Version)) throw new RulesException("Rules pack needs a version.");
        if (Dice.Count < 1 || Dice.Faces < 2) throw new RulesException("Rules pack dice must be at least 1 die of 2 faces.");
        if (Domains.Count == 0) throw new RulesException("Rules pack has no domains.");
        RequireUnique("domain", Domains.Select(d => d.Name));
        RequireUnique("attribute", Domains.SelectMany(d => d.Attributes));
        RequireUnique("pool or track", Domains.SelectMany(d => new[] { d.Pool, d.Track }));
        foreach (var d in Domains)
            if (d.Attributes.Count == 0 || string.IsNullOrWhiteSpace(d.Pool) || string.IsNullOrWhiteSpace(d.Track))
                throw new RulesException($"Domain '{d.Name}' needs attributes, a pool and a track.");
        if (SkillRanks.Count == 0 || SkillRanks[0].Rank != 0)
            throw new RulesException("Skill ranks must start at rank 0.");
        for (int i = 1; i < SkillRanks.Count; i++)
            if (SkillRanks[i].Rank != SkillRanks[i - 1].Rank + 1)
                throw new RulesException("Skill ranks must count up by 1.");
        if (Rungs.Count == 0) throw new RulesException("Rules pack has no difficulty rungs.");
        for (int i = 1; i < Rungs.Count; i++)
            if (Rungs[i].Target <= Rungs[i - 1].Target)
                throw new RulesException("Difficulty rungs must go up.");
        if (Levels.Min < 1 || Levels.Max < Levels.Min) throw new RulesException("Level range is invalid.");
        if (Levels.TierStartLevels.Count == 0 || Levels.TierStartLevels[0] != Levels.Min)
            throw new RulesException("Tier 1 must start at the minimum level.");
        for (int i = 1; i < Levels.TierStartLevels.Count; i++)
            if (Levels.TierStartLevels[i] <= Levels.TierStartLevels[i - 1])
                throw new RulesException("Tier start levels must go up.");
        if (Outcomes.ExpertMargin < 1 || Outcomes.MessyMargin < 0)
            throw new RulesException("Outcome margins are invalid.");
        if (Outcomes.SuperMinFace < 1 || Outcomes.SuperMinFace > Dice.Faces)
            throw new RulesException("Super face must be on the die.");

        RollBonus = Formula.Parse("rollBonus", Formulas.RollBonus, new[] { Names.Attribute, Names.Rank });
        PoolMax = Formula.Parse("poolMax", Formulas.PoolMax, new[] { Names.SpeciesBase, Names.Tier, Names.Domain, Names.Level, Names.Bonus });
        Recharge = Formula.Parse("recharge", Formulas.Recharge, new[] { Names.Domain, Names.Tier, Names.Level, Names.Bonus });
        TrackMax = Formula.Parse("trackMax", Formulas.TrackMax, new[] { Names.SpeciesBase, Names.Domain, Names.Tier, Names.Level, Names.Bonus });
    }

    private static void RequireUnique(string what, IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names)
            if (!seen.Add(n))
                throw new RulesException($"Duplicate {what} '{n}' in rules pack.");
    }

    // ---- Lookups ------------------------------------------------------------

    /// <summary>Tier for a level: the number of tier start levels at or below it (levels 1-10 are tier 1, 11-20 tier 2, ...).</summary>
    public int TierFor(int level) => Math.Max(1, Levels.TierStartLevels.Count(start => start <= level));

    public int MaxRank => SkillRanks[^1].Rank;

    public string RankName(int rank) => SkillRanks.FirstOrDefault(r => r.Rank == rank)?.Name ?? $"rank {rank}";

    public DomainRules? DomainOfAttribute(string attribute) =>
        Domains.FirstOrDefault(d => d.Attributes.Contains(attribute, StringComparer.OrdinalIgnoreCase));

    public string? CanonicalAttribute(string name) =>
        Domains.SelectMany(d => d.Attributes).FirstOrDefault(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds the domain that owns a pool or track name.</summary>
    public DomainRules? DomainOfResource(string name, out bool isPool)
    {
        foreach (var d in Domains)
        {
            if (string.Equals(d.Pool, name, StringComparison.OrdinalIgnoreCase)) { isPool = true; return d; }
            if (string.Equals(d.Track, name, StringComparison.OrdinalIgnoreCase)) { isPool = false; return d; }
        }
        isPool = false;
        return null;
    }

    public int RollBonusFor(int attribute, int rank) =>
        RollBonus.Evaluate(Values((Names.Attribute, attribute), (Names.Rank, rank)));

    internal static Dictionary<string, int> Values(params (string Name, int Value)[] pairs)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (n, v) in pairs) d[n] = v;
        return d;
    }
}

public sealed class DiceRules
{
    public int Count { get; init; } = 2;
    public int Faces { get; init; } = 20;
}

public sealed class DomainRules
{
    public string Name { get; init; } = "";
    public List<string> Attributes { get; init; } = new();
    public string Pool { get; init; } = "";
    public string Track { get; init; } = "";
    public string ResilienceSkill { get; init; } = "";
}

public sealed class SkillRank
{
    public int Rank { get; init; }
    public string Name { get; init; } = "";
}

public sealed class Rung
{
    public string Name { get; init; } = "";
    public int Target { get; init; }
    public string Kind { get; init; } = "";
}

public sealed class LevelRules
{
    public int Min { get; init; } = 1;
    public int Max { get; init; } = 50;
    public List<int> TierStartLevels { get; init; } = new();
}

public sealed class FormulaTexts
{
    public string? RollBonus { get; init; }
    public string? PoolMax { get; init; }
    public string? Recharge { get; init; }
    public string? TrackMax { get; init; }
}

public sealed class OutcomeRules
{
    /// <summary>Messy: missing the target by this much or less, only where an effect defines a Messy result.</summary>
    public int MessyMargin { get; init; } = 3;
    /// <summary>Expert: beating the target by this much or more (and not a Super).</summary>
    public int ExpertMargin { get; init; } = 10;
    /// <summary>A die showing this face or higher makes a Super (expansion perks lower it to 19).</summary>
    public int SuperMinFace { get; init; } = 20;
    /// <summary>What a Super face does for a roll that missed the target.</summary>
    public SuperRescue SuperRescue { get; init; } = SuperRescue.MessyBand;
}

/// <summary>Which missed rolls a Super face (a natural 20) turns into a success.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SuperRescue>))]
public enum SuperRescue
{
    /// <summary>None: a miss stays a miss.</summary>
    None,
    /// <summary>Only a roll in the Messy band (within messyMargin of the target), whether or not the effect defines Messy.</summary>
    MessyBand,
    /// <summary>Any miss (the earlier rule).</summary>
    AnyMiss,
}

public sealed class DamageRules
{
    /// <summary>Track damage when a hit breaks through an empty pool.</summary>
    public int BreakthroughTrackDamage { get; init; } = 1;
}

public sealed class CreationRules
{
    public int DomainStart { get; init; } = 1;
    public int DomainPoints { get; init; } = 3;
    /// <summary>Levels that each grant one more domain point.</summary>
    public List<int> BonusDomainPointLevels { get; init; } = new();
    public int AttributeStart { get; init; } = 1;
    /// <summary>Each domain's attribute pool is this plus the domain value.</summary>
    public int AttributePoolBase { get; init; } = 3;
    /// <summary>Raising an attribute above this value costs double.</summary>
    public int AttributeDoubleCostAbove { get; init; } = 3;
    public int AttributeMax { get; init; } = 6;

    public int DomainPointsAt(int level) => DomainPoints + BonusDomainPointLevels.Count(l => l <= level);

    /// <summary>Points spent to raise an attribute from the start value.</summary>
    public int AttributeCost(int value)
    {
        int cost = 0;
        for (int v = AttributeStart + 1; v <= value; v++)
            cost += v > AttributeDoubleCostAbove ? 2 : 1;
        return cost;
    }
}
