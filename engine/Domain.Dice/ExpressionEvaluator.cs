using System;
using System.Collections.Generic;
using System.Linq;

namespace Domain.Dice;

/// <summary>Validates and evaluates an <see cref="Expr"/>, building the detailed breakdown as it goes.</summary>
public static class ExpressionEvaluator
{
    /// <summary>
    /// Checks everything that can be checked without rolling: every symbol is defined, and no
    /// division is by a dice-free part that comes to zero. Throws <see cref="DiceException"/> on the first problem.
    /// </summary>
    public static void Validate(Expr expr, SymbolTable symbols, DivisionMode division)
    {
        try
        {
            ValidateNode(expr, symbols, division);
        }
        catch (OverflowException)
        {
            throw new DiceException("Result is too large.");
        }
    }

    /// <summary>Validates, then rolls and evaluates.</summary>
    public static (int Total, string Detail) Evaluate(Expr expr, IDiceRoller roller, SymbolTable symbols, DivisionMode division)
    {
        Validate(expr, symbols, division);
        return EvaluateValidated(expr, roller, symbols, division);
    }

    /// <summary>Rolls and evaluates an expression that has already passed <see cref="Validate"/>.</summary>
    public static (int Total, string Detail) EvaluateValidated(Expr expr, IDiceRoller roller, SymbolTable symbols, DivisionMode division)
    {
        try
        {
            return Eval(expr, roller, symbols, division, tight: false);
        }
        catch (OverflowException)
        {
            throw new DiceException("Result is too large.");
        }
    }

    private static void ValidateNode(Expr expr, SymbolTable symbols, DivisionMode division)
    {
        switch (expr)
        {
            case SymbolExpr s when !symbols.TryGet(s.Name, out _):
                throw new DiceException($"Unknown symbol '{s.Name}'.");
            case GroupExpr g:
                ValidateNode(g.Inner, symbols, division);
                break;
            case NegateExpr n:
                ValidateNode(n.Operand, symbols, division);
                break;
            case BinaryExpr b:
                ValidateNode(b.Left, symbols, division);
                ValidateNode(b.Right, symbols, division);
                // A dice-free divisor can be worked out now; refuse zero before anything is rolled.
                if (b.Op == '/' && !ContainsDice(b.Right) &&
                    Eval(b.Right, NoDice.Instance, symbols, division, tight: false).Item1 == 0)
                    throw new DiceException("Division by zero.");
                break;
        }
    }

    private static bool ContainsDice(Expr expr) => expr switch
    {
        DiceExpr => true,
        GroupExpr g => ContainsDice(g.Inner),
        NegateExpr n => ContainsDice(n.Operand),
        BinaryExpr b => ContainsDice(b.Left) || ContainsDice(b.Right),
        _ => false,
    };

    /// <summary>Used to evaluate dice-free parts during validation; rolling through it is a bug.</summary>
    private sealed class NoDice : IDiceRoller
    {
        public static readonly NoDice Instance = new();
        public IReadOnlyList<int> Roll(int count, int faces) =>
            throw new InvalidOperationException("Dice rolled during validation.");
    }

    // "tight" means the node is an operand of *, /, unary minus or the right side of -,
    // so a multi-die term must be bracketed to read correctly: (<3> + <4>) * 2.
    private static (int, string) Eval(Expr expr, IDiceRoller roller, SymbolTable symbols, DivisionMode division, bool tight)
    {
        switch (expr)
        {
            case NumberExpr n:
                return (n.Value, n.Value.ToString());

            case DiceExpr d:
            {
                var rolls = roller.Roll(d.Count, d.Faces);
                int sum = checked(rolls.Sum());
                string text = string.Join(" + ", rolls.Select(r => $"<{r}>"));
                if (rolls.Count > 1 && tight) text = $"({text})";
                return (sum, text);
            }

            case SymbolExpr s:
                if (!symbols.TryGet(s.Name, out int value))
                    throw new DiceException($"Unknown symbol '{s.Name}'.");
                return (value, $"{s.Name}={value}");

            case GroupExpr g:
            {
                var (v, t) = Eval(g.Inner, roller, symbols, division, tight: false);
                return (v, $"({t})");
            }

            case NegateExpr neg:
            {
                var (v, t) = Eval(neg.Operand, roller, symbols, division, tight: true);
                return (checked(-v), $"-{t}");
            }

            case BinaryExpr b:
            {
                bool leftTight = b.Op is '*' or '/';
                bool rightTight = b.Op is '*' or '/' or '-';
                var (l, lt) = Eval(b.Left, roller, symbols, division, leftTight);
                var (r, rt) = Eval(b.Right, roller, symbols, division, rightTight);
                int v = b.Op switch
                {
                    '+' => checked(l + r),
                    '-' => checked(l - r),
                    '*' => checked(l * r),
                    '/' => Divide(l, r, division),
                    _ => throw new InvalidOperationException($"Unknown operator {b.Op}"),
                };
                return (v, $"{lt} {b.Op} {rt}");
            }

            default:
                throw new InvalidOperationException($"Unknown expression {expr.GetType().Name}");
        }
    }

    /// <summary>Truncate rounds down (7/2 = 3, -7/2 = -4); Round sends .5 and above up (5/2 = 3, 7/3 = 2).</summary>
    public static int Divide(int left, int right, DivisionMode mode)
    {
        if (right == 0)
            throw new DiceException("Division by zero.");
        decimal exact = (decimal)left / right;
        decimal result = mode == DivisionMode.Round ? Math.Floor(exact + 0.5m) : Math.Floor(exact);
        return checked((int)result);
    }
}
