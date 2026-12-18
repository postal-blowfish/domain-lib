using System;
using System.Linq;

namespace Domain.Dice;

/// <summary>Evaluates an <see cref="Expr"/> to a total, building the detailed breakdown as it goes.</summary>
public static class ExpressionEvaluator
{
    public static (int Total, string Detail) Evaluate(Expr expr, IDiceRoller roller, SymbolTable symbols, DivisionMode division)
    {
        CheckSymbols(expr, symbols); // fail before any dice are rolled
        try
        {
            return Eval(expr, roller, symbols, division, tight: false);
        }
        catch (OverflowException)
        {
            throw new DiceException("Result is too large.");
        }
    }

    private static void CheckSymbols(Expr expr, SymbolTable symbols)
    {
        switch (expr)
        {
            case SymbolExpr s when !symbols.TryGet(s.Name, out _):
                throw new DiceException($"Unknown symbol '{s.Name}'.");
            case GroupExpr g: CheckSymbols(g.Inner, symbols); break;
            case NegateExpr n: CheckSymbols(n.Operand, symbols); break;
            case BinaryExpr b: CheckSymbols(b.Left, symbols); CheckSymbols(b.Right, symbols); break;
        }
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

    /// <summary>Truncate rounds down (7/2 = 3); Round sends .5 and above up (5/2 = 3, 7/3 = 2).</summary>
    public static int Divide(int left, int right, DivisionMode mode)
    {
        if (right == 0)
            throw new DiceException("Division by zero.");
        decimal exact = (decimal)left / right;
        decimal result = mode == DivisionMode.Round ? Math.Floor(exact + 0.5m) : Math.Floor(exact);
        return checked((int)result);
    }
}
