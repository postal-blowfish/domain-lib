using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Domain.Rules;
using Godot;

namespace DomainLib;

/// <summary>Character and rules commands for the log window: /sheet, /level, /dmg, /odds.</summary>
public partial class LogWindow
{
    private const string RulesPath = "res://data/rules/core.rules.json";
    private const string CharacterPath = "res://data/characters/sample.character.json";

    private RulesPack? _rules;
    private Character? _character;

    private void LoadRulesAndCharacter()
    {
        try
        {
            _rules = RulesPack.Load(ReadText(RulesPath));
            _character = Character.Load(ReadText(CharacterPath));
            Write($"Rules {_rules.Id} {_rules.Version} ({_rules.Status}) loaded; character '{_character.Name}' loaded.", InfoColor);
            foreach (var problem in Characters.Validate(_rules, _character))
                Write("Character: " + problem, ErrorColor);
        }
        catch (RulesException ex)
        {
            Write("Rules or character not loaded: " + ex.Message, ErrorColor);
        }
    }

    private static string ReadText(string path)
    {
        string text = FileAccess.GetFileAsString(path);
        var error = FileAccess.GetOpenError();
        if (error != Error.Ok)
            throw new RulesException($"Can't read {path}: {error}.");
        return text;
    }

    /// <summary>Returns false when the command isn't one of these.</summary>
    private bool RunCharacterCommand(string command, string[] args)
    {
        switch (command)
        {
            case "/sheet":
                ShowSheet();
                return true;

            case "/level":
            {
                var (rules, c) = Loaded();
                if (args.Length != 1 || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out int level)
                    || level < rules.Levels.Min || level > rules.Levels.Max)
                    throw new RulesException($"Usage: /level N ({rules.Levels.Min}-{rules.Levels.Max})");
                c.Level = level;
                // Current values stay where they are; clamp any that are now above their max.
                foreach (var d in CharacterSheet.Calculate(rules, c).Domains)
                {
                    c.Current[d.Pool.Name] = Math.Min(d.Pool.Current, d.Pool.Max);
                    c.Current[d.Track.Name] = Math.Min(d.Track.Current, d.Track.Max);
                }
                Write($"Level {level} (tier {rules.TierFor(level)}).", InfoColor);
                foreach (var problem in Characters.Validate(rules, c))
                    Write("Character: " + problem, ErrorColor);
                ShowSheet();
                return true;
            }

            case "/dmg":
            {
                var (rules, c) = Loaded();
                if (args.Length != 2 || !Domain.Dice.SymbolTable.TryParseValue(args[1], out int amount))
                    throw new RulesException("Usage: /dmg POOL|TRACK amount (e.g. /dmg Stamina 5; a negative amount restores)");
                Write(Characters.ApplyDamage(rules, c, args[0], amount), InfoColor);
                return true;
            }

            case "/odds":
                ShowOdds(args);
                return true;

            default:
                return false;
        }
    }

    private (RulesPack, Character) Loaded() =>
        _rules != null && _character != null
            ? (_rules, _character)
            : throw new RulesException("No rules or character loaded.");

    private void ShowSheet()
    {
        var (rules, c) = Loaded();
        var sheet = CharacterSheet.Calculate(rules, c);
        var sb = new StringBuilder();
        sb.AppendLine($"{sheet.Name}  level {sheet.Level}  tier {sheet.Tier}  rules {sheet.RulesId} {sheet.RulesVersion}");
        foreach (var d in sheet.Domains)
        {
            string attributes = string.Join("  ", d.Attributes.Select(a => $"{a.Name} {a.Value}"));
            sb.AppendLine($"{d.Name,-5}{d.Value,2}  {attributes,-24}  {d.Pool.Name,-8}{d.Pool.Current,4}/{d.Pool.Max,-4} +{d.Pool.Recharge}/turn  {d.Track.Name,-9}{d.Track.Current,3}/{d.Track.Max}");
        }
        sb.AppendLine("Skills: " + (c.Skills.Count == 0 ? "none" : string.Join(", ", c.Skills.Select(s => $"{s.Name} {rules.RankName(s.Rank)}"))));
        sb.AppendLine("Modifiers: " + (c.Modifiers.Count == 0 ? "none" : string.Join(", ", c.Modifiers.Select(m => $"{m.Target} {m.Amount:+0;-0} ({m.Source})"))));
        sb.Append("Classes, conditions, features: " + Refs(c));
        WriteMono(sb.ToString(), ResultColor);
    }

    private static string Refs(Character c)
    {
        var ids = c.Classes.Select(x => "class " + x.Id)
            .Concat(c.Conditions.Select(x => "condition " + x.Id))
            .Concat(c.Features.Select(x => "feature " + x.Id))
            .Concat(c.RacialFeatures.Select(x => "racial " + x.Id))
            .ToList();
        return ids.Count == 0 ? "none yet (placeholders)" : string.Join(", ", ids);
    }

    private void ShowOdds(string[] args)
    {
        if (_rules == null) throw new RulesException("No rules loaded.");
        var rules = _rules;
        string usage = $"Usage: /odds ATTRIBUTE RANK [bonus]  (attribute is a number or an attribute name, rank 0-{rules.MaxRank})";
        if (args.Length is < 2 or > 3) throw new RulesException(usage);

        string attributeLabel;
        if (Domain.Dice.SymbolTable.TryParseValue(args[0], out int attribute))
            attributeLabel = $"Attribute {attribute}";
        else if (rules.CanonicalAttribute(args[0]) is string name && _character != null)
        {
            attribute = _character.Attributes.GetValueOrDefault(name, rules.CharacterCreation.AttributeStart);
            attributeLabel = $"{name} {attribute}";
        }
        else throw new RulesException(usage);

        if (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out int rank) || rank > rules.MaxRank)
            throw new RulesException(usage);
        int extra = 0;
        if (args.Length == 3 && !Domain.Dice.SymbolTable.TryParseValue(args[2], out extra))
            throw new RulesException(usage);

        var rows = OddsCalculator.ForAllRungs(rules, attribute, rank, extra);
        int bonus = rows[0].Odds.Bonus;
        var sb = new StringBuilder();
        sb.AppendLine($"{attributeLabel}, rank {rank} ({rules.RankName(rank)})" + (extra != 0 ? $", {extra:+0;-0} bonus" : "") + $": rolls {rules.Dice.Count}d{rules.Dice.Faces} {bonus:+0;-0}");
        sb.AppendLine($"{"Rung",-13}{"Target",6}{"Fail",8}{"Messy",8}{"Basic",8}{"Expert",8}{"Super",8}{"Epic",8}{"Success",9}");
        foreach (var row in rows)
        {
            var o = row.Odds;
            sb.AppendLine($"{row.Rung.Name,-13}{row.Rung.Target,6}{Pct(o.Chance(ResultTier.Fail)),8}{Pct(o.Chance(ResultTier.Messy)),8}" +
                          $"{Pct(o.Chance(ResultTier.Basic)),8}{Pct(o.Chance(ResultTier.Expert)),8}{Pct(o.Chance(ResultTier.Super)),8}" +
                          $"{Pct(o.Chance(ResultTier.EpicSuper)),8}{Pct(o.SuccessChance),9}");
        }
        sb.Append("Messy counts as Fail wherever an effect defines no Messy result. Success = Basic or better.");
        WriteMono(sb.ToString(), ResultColor);
    }

    private static string Pct(double chance) => (chance * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
