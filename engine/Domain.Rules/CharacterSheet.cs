using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Rules;

public sealed record PoolLine(string Name, int Current, int Max, int Recharge);
public sealed record TrackLine(string Name, int Current, int Max);
public sealed record AttributeLine(string Name, int Value);
public sealed record DomainLine(string Name, int Value, IReadOnlyList<AttributeLine> Attributes, PoolLine Pool, TrackLine Track);

/// <summary>A character's numbers as calculated from the rules pack. Nothing here is stored.</summary>
public sealed record CharacterSheet(string Name, int Level, int Tier, string RulesId, string RulesVersion, IReadOnlyList<DomainLine> Domains)
{
    public static CharacterSheet Calculate(RulesPack rules, Character c)
    {
        int tier = rules.TierFor(c.Level);
        var domains = new List<DomainLine>();
        foreach (var d in rules.Domains)
        {
            int domain = c.Domains.GetValueOrDefault(d.Name, rules.CharacterCreation.DomainStart);
            var attributes = d.Attributes
                .Select(a => new AttributeLine(a, c.Attributes.GetValueOrDefault(a, rules.CharacterCreation.AttributeStart)))
                .ToList();

            int poolMax = Characters.PoolMax(rules, c, d, tier, domain);
            int recharge = Characters.Recharge(rules, c, d, tier, domain);
            int trackMax = Characters.TrackMax(rules, c, d, tier, domain);
            var pool = new PoolLine(d.Pool, c.Current.GetValueOrDefault(d.Pool, poolMax), poolMax, recharge);
            var track = new TrackLine(d.Track, c.Current.GetValueOrDefault(d.Track, trackMax), trackMax);
            domains.Add(new DomainLine(d.Name, domain, attributes, pool, track));
        }
        return new CharacterSheet(c.Name, c.Level, tier, rules.Id, rules.Version, domains);
    }
}

/// <summary>Character rules: calculated values, validation and damage.</summary>
public static class Characters
{
    public static int Bonus(Character c, string target) =>
        c.Modifiers.Where(m => string.Equals(m.Target, target, StringComparison.OrdinalIgnoreCase)).Sum(m => m.Amount);

    public static int PoolMax(RulesPack rules, Character c, DomainRules d, int tier, int domain) =>
        rules.PoolMax.Evaluate(RulesPack.Values(
            (RulesPack.Names.SpeciesBase, c.Species.PoolBase.GetValueOrDefault(d.Pool)),
            (RulesPack.Names.Tier, tier), (RulesPack.Names.Domain, domain), (RulesPack.Names.Level, c.Level),
            (RulesPack.Names.Bonus, Bonus(c, d.Pool + ".max"))));

    public static int Recharge(RulesPack rules, Character c, DomainRules d, int tier, int domain) =>
        rules.Recharge.Evaluate(RulesPack.Values(
            (RulesPack.Names.Tier, tier), (RulesPack.Names.Domain, domain), (RulesPack.Names.Level, c.Level),
            (RulesPack.Names.Bonus, Bonus(c, d.Pool + ".recharge"))));

    public static int TrackMax(RulesPack rules, Character c, DomainRules d, int tier, int domain) =>
        rules.TrackMax.Evaluate(RulesPack.Values(
            (RulesPack.Names.SpeciesBase, c.Species.TrackBase.GetValueOrDefault(d.Track)),
            (RulesPack.Names.Tier, tier), (RulesPack.Names.Domain, domain), (RulesPack.Names.Level, c.Level),
            (RulesPack.Names.Bonus, Bonus(c, d.Track + ".max"))));

    /// <summary>Checks a character against the rules pack. Returns the problems found; empty means valid.</summary>
    public static IReadOnlyList<string> Validate(RulesPack rules, Character c)
    {
        var problems = new List<string>();
        var cc = rules.CharacterCreation;

        if (string.IsNullOrWhiteSpace(c.Name)) problems.Add("Character has no name.");
        if (!string.Equals(c.Rules.Id, rules.Id, StringComparison.OrdinalIgnoreCase))
            problems.Add($"Character was built with rules '{c.Rules.Id}', not '{rules.Id}'.");
        else if (c.Rules.Version != rules.Version)
            problems.Add($"Character was built with rules version {c.Rules.Version}; loaded version is {rules.Version}.");
        if (c.Level < rules.Levels.Min || c.Level > rules.Levels.Max)
            problems.Add($"Level must be {rules.Levels.Min}-{rules.Levels.Max} (is {c.Level}).");

        // Unknown names catch typos in hand-edited files.
        foreach (var name in c.Domains.Keys.Where(k => rules.Domains.All(d => !string.Equals(d.Name, k, StringComparison.OrdinalIgnoreCase))))
            problems.Add($"Unknown domain '{name}'.");
        foreach (var name in c.Attributes.Keys.Where(k => rules.CanonicalAttribute(k) == null))
            problems.Add($"Unknown attribute '{name}'.");
        foreach (var name in c.Current.Keys.Where(k => rules.DomainOfResource(k, out _) == null))
            problems.Add($"Unknown pool or track '{name}'.");
        foreach (var m in c.Modifiers)
            if (!IsValidModifierTarget(rules, m.Target))
                problems.Add($"Modifier from '{m.Source}' has unknown target '{m.Target}'. Use <Pool or Track>.max or <Pool>.recharge.");

        int spent = 0;
        foreach (var d in rules.Domains)
        {
            int domain = c.Domains.GetValueOrDefault(d.Name, cc.DomainStart);
            if (domain < cc.DomainStart) problems.Add($"{d.Name} must be at least {cc.DomainStart} (is {domain}).");
            spent += Math.Max(0, domain - cc.DomainStart);

            int attributePool = cc.AttributePoolBase + domain;
            int cost = 0;
            foreach (var a in d.Attributes)
            {
                int value = c.Attributes.GetValueOrDefault(a, cc.AttributeStart);
                if (value < cc.AttributeStart || value > cc.AttributeMax)
                    problems.Add($"{a} must be {cc.AttributeStart}-{cc.AttributeMax} (is {value}).");
                cost += cc.AttributeCost(value);
            }
            if (cost > attributePool)
                problems.Add($"{d.Name} attributes cost {cost} points; the pool is {attributePool} (3 + {d.Name}).");
        }
        int allowed = cc.DomainPointsAt(c.Level);
        if (spent > allowed)
            problems.Add($"Domains use {spent} points; level {c.Level} allows {allowed}.");

        foreach (var s in c.Skills)
        {
            if (string.IsNullOrWhiteSpace(s.Name)) problems.Add("A skill has no name.");
            if (s.Rank < 0 || s.Rank > rules.MaxRank) problems.Add($"Skill '{s.Name}' rank must be 0-{rules.MaxRank} (is {s.Rank}).");
        }

        var sheet = CharacterSheet.Calculate(rules, c);
        foreach (var d in sheet.Domains)
        {
            if (d.Pool.Current < 0 || d.Pool.Current > d.Pool.Max)
                problems.Add($"{d.Pool.Name} must be 0-{d.Pool.Max} (is {d.Pool.Current}).");
            if (d.Track.Current > d.Track.Max)
                problems.Add($"{d.Track.Name} can't be above {d.Track.Max} (is {d.Track.Current}).");
        }
        return problems;
    }

    private static bool IsValidModifierTarget(RulesPack rules, string target)
    {
        int dot = target.LastIndexOf('.');
        if (dot <= 0) return false;
        string name = target.Substring(0, dot), stat = target.Substring(dot + 1);
        if (rules.DomainOfResource(name, out bool isPool) == null) return false;
        return string.Equals(stat, "max", StringComparison.OrdinalIgnoreCase)
            || (isPool && string.Equals(stat, "recharge", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Applies damage to a pool or track. Damage to a pool that empties it and has some left over
    /// breaks through: the pool goes to 0 and the domain track loses the breakthrough amount.
    /// A negative amount restores, up to the max, and never breaks through.
    /// Tracks can go below 0 (Down). Per-round reduction of later breakthroughs isn't modelled yet.
    /// </summary>
    public static string ApplyDamage(RulesPack rules, Character c, string resource, int amount)
    {
        var d = rules.DomainOfResource(resource, out bool isPool)
            ?? throw new RulesException($"Unknown pool or track '{resource}'.");
        var sheet = CharacterSheet.Calculate(rules, c);
        var line = sheet.Domains.First(x => x.Name == d.Name);

        if (!isPool)
        {
            int track = amount < 0 ? Math.Min(line.Track.Max, line.Track.Current - amount) : line.Track.Current - amount;
            c.Current[d.Track] = track;
            return $"{d.Track} {line.Track.Current} -> {track}/{line.Track.Max}" + (track <= 0 ? " (Down)" : "");
        }

        if (amount < 0)
        {
            int restored = Math.Min(line.Pool.Max, line.Pool.Current - amount);
            c.Current[d.Pool] = restored;
            return $"{d.Pool} {line.Pool.Current} -> {restored}/{line.Pool.Max}";
        }

        int pool = line.Pool.Current - amount;
        if (pool >= 0)
        {
            c.Current[d.Pool] = pool;
            return $"{d.Pool} {line.Pool.Current} -> {pool}/{line.Pool.Max}";
        }

        int trackAfter = line.Track.Current - rules.Damage.BreakthroughTrackDamage;
        c.Current[d.Pool] = 0;
        c.Current[d.Track] = trackAfter;
        return $"{d.Pool} {line.Pool.Current} -> 0/{line.Pool.Max}, broke through: {d.Track} {line.Track.Current} -> {trackAfter}/{line.Track.Max}"
            + (trackAfter <= 0 ? " (Down)" : "");
    }
}
