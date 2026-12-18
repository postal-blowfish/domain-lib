using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Dice;

namespace Domain.Rules;

/// <summary>
/// A rules formula stored as text in the rules pack, e.g. "ATTRIBUTE * (1 + RANK)".
/// It uses the dice expression language without dice, targets or division: numbers, named values, + - * and parentheses.
/// Names are checked when the pack loads, so a typo fails at load rather than in play.
/// </summary>
public sealed class Formula
{
    private static readonly DiceSettings ParseSettings = new() { AllowDivision = false };

    private readonly Expr _expr;

    public string Text { get; }
    public IReadOnlyList<string> Names { get; }

    private Formula(string text, Expr expr, IReadOnlyList<string> names)
    {
        Text = text;
        _expr = expr;
        Names = names;
    }

    /// <param name="allowedNames">The names this formula may use; anything else is refused.</param>
    public static Formula Parse(string key, string? text, IEnumerable<string> allowedNames)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new RulesException($"Formula '{key}' is missing.");

        ParsedRoll parsed;
        try
        {
            parsed = RollParser.Parse(text, ParseSettings);
        }
        catch (DiceException ex)
        {
            throw new RulesException($"Formula '{key}' (\"{text}\"): {ex.Message}");
        }
        if (parsed.Target != null)
            throw new RulesException($"Formula '{key}' (\"{text}\") can't have a '|' target.");

        var names = new List<string>();
        Walk(parsed.Expression, key, text, names);

        var allowed = new HashSet<string>(allowedNames, StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
            if (!allowed.Contains(name))
                throw new RulesException($"Formula '{key}' (\"{text}\") uses unknown name '{name}'. Allowed: {string.Join(", ", allowed.OrderBy(n => n))}.");

        return new Formula(text, parsed.Expression, names.Distinct().ToList());
    }

    private static void Walk(Expr expr, string key, string text, List<string> names)
    {
        switch (expr)
        {
            case DiceExpr:
                throw new RulesException($"Formula '{key}' (\"{text}\") can't contain dice.");
            case SymbolExpr s: names.Add(s.Name); break;
            case GroupExpr g: Walk(g.Inner, key, text, names); break;
            case NegateExpr n: Walk(n.Operand, key, text, names); break;
            case BinaryExpr b: Walk(b.Left, key, text, names); Walk(b.Right, key, text, names); break;
        }
    }

    /// <summary>Evaluates with the given values. Every name the formula uses must be supplied.</summary>
    public int Evaluate(IReadOnlyDictionary<string, int> values)
    {
        var symbols = new SymbolTable();
        foreach (var name in Names)
        {
            if (!values.TryGetValue(name, out int v))
                throw new RulesException($"Formula \"{Text}\" needs a value for {name}.");
            symbols.Set(name, v);
        }
        try
        {
            return ExpressionEvaluator.Evaluate(_expr, NoDice.Instance, symbols, DivisionMode.Truncate).Total;
        }
        catch (DiceException ex)
        {
            throw new RulesException($"Formula \"{Text}\": {ex.Message}");
        }
    }

    private sealed class NoDice : IDiceRoller
    {
        public static readonly NoDice Instance = new();
        public IReadOnlyList<int> Roll(int count, int faces) => throw new InvalidOperationException("Formulas don't roll dice.");
    }
}
