using System.Collections.Generic;
using System.Globalization;

namespace Domain.Dice;

/// <summary>
/// A parsed roll: the expression to roll and, if given, the target expression it is held against.
/// The target is as flexible as the roll itself (dice, symbols, numbers, operators), so
/// "2d20+TAL | DT+5" and contested rolls like "2d20+TAL | 1d20+DEF" both work.
/// </summary>
public sealed record ParsedRoll(Expr Expression, Expr? Target);

/// <summary>
/// Turns text such as "2d20+TAL | DT+5" into a <see cref="ParsedRoll"/>.
/// The target after "|" is peeled off here and held; the roller never sees the comparison.
/// Both sides are fully parsed and dice-validated before anything is returned.
/// </summary>
public static class RollParser
{
    public static ParsedRoll Parse(string input, DiceSettings settings)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new DiceException("Nothing to roll.");

        int pipe = input.IndexOf('|');
        if (pipe < 0)
            return new ParsedRoll(ParseExpression(input, settings, "Nothing to roll."), null);

        if (input.IndexOf('|', pipe + 1) >= 0)
            throw new DiceException("Only one '|' target is allowed.");

        var expr = ParseExpression(input.Substring(0, pipe), settings, "Nothing to roll before '|'.");
        var target = ParseExpression(input.Substring(pipe + 1), settings, "Missing target after '|'.");
        return new ParsedRoll(expr, target);
    }

    private static Expr ParseExpression(string text, DiceSettings settings, string emptyMessage)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new DiceException(emptyMessage);
        var tokens = Tokenize(text, settings.Validation);
        if (!settings.AllowDivision && tokens.Exists(t => t.Kind == Kind.Slash))
            throw new DiceException("Division is turned off.");
        return new Parser(tokens).ParseAll();
    }

    // ---- Tokenizer -------------------------------------------------------

    private enum Kind { Number, Dice, Symbol, Plus, Minus, Star, Slash, LParen, RParen, End }

    private readonly record struct Token(Kind Kind, string Text, int Value = 0, DiceExpr? Dice = null);

    private static bool IsLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
    private static bool IsDigit(char c) => c >= '0' && c <= '9';
    private static bool IsIdent(char c) => IsLetter(c) || IsDigit(c);

    private static List<Token> Tokenize(string s, ValidationMode validation)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            switch (c)
            {
                case '+': tokens.Add(new Token(Kind.Plus, "+")); i++; continue;
                case '-': case '\u2212': tokens.Add(new Token(Kind.Minus, "-")); i++; continue;
                case '*': case '\u00D7': tokens.Add(new Token(Kind.Star, "*")); i++; continue;
                case '/': case '\u00F7': tokens.Add(new Token(Kind.Slash, "/")); i++; continue;
                case '(': tokens.Add(new Token(Kind.LParen, "(")); i++; continue;
                case ')': tokens.Add(new Token(Kind.RParen, ")")); i++; continue;
            }

            if (IsDigit(c))
            {
                int start = i;
                while (i < s.Length && IsDigit(s[i])) i++;
                string digits = s.Substring(start, i - start);
                if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                    throw new DiceException($"Number '{digits}' is too large.");

                if (i < s.Length && IsDiceStart(s, i))
                {
                    tokens.Add(ReadDice(s, ref i, n, digits, validation));
                    continue;
                }
                if (i < s.Length && IsLetter(s[i]))
                    throw new DiceException($"Unexpected '{s[i]}' after {digits}. Dice are written like 3d6.");
                tokens.Add(new Token(Kind.Number, digits, n));
                continue;
            }

            if (IsDiceStart(s, i))
            {
                tokens.Add(ReadDice(s, ref i, null, "", validation));
                continue;
            }

            if (IsLetter(c))
            {
                int start = i;
                while (i < s.Length && IsIdent(s[i])) i++;
                string name = s.Substring(start, i - start).ToUpperInvariant();
                tokens.Add(new Token(Kind.Symbol, name));
                continue;
            }

            throw new DiceException($"Unexpected character '{c}'.");
        }
        tokens.Add(new Token(Kind.End, "end of input"));
        return tokens;
    }

    /// <summary>True when s[i] is 'd' followed by a digit or '%'.</summary>
    private static bool IsDiceStart(string s, int i) =>
        (s[i] == 'd' || s[i] == 'D') && i + 1 < s.Length && (IsDigit(s[i + 1]) || s[i + 1] == '%');

    private static Token ReadDice(string s, ref int i, int? count, string countText, ValidationMode validation)
    {
        int start = i;
        i++; // 'd'
        if (s[i] == '%')
        {
            i++;
            if (i < s.Length && IsIdent(s[i]))
                throw new DiceException($"Unexpected '{s[i]}' after d%.");
            // d% always rolls a single d100; any count in front is ignored.
            return new Token(Kind.Dice, countText + "d%", Dice: new DiceExpr(1, 100, true));
        }

        int facesStart = i;
        while (i < s.Length && IsDigit(s[i])) i++;
        string facesText = s.Substring(facesStart, i - facesStart);
        if (i < s.Length && IsIdent(s[i]))
        {
            int end = i;
            while (end < s.Length && IsIdent(s[end])) end++;
            throw new DiceException($"'{countText}{s.Substring(start, end - start)}' is not valid dice.");
        }
        if (!int.TryParse(facesText, NumberStyles.None, CultureInfo.InvariantCulture, out int faces))
            faces = int.MaxValue; // rejected by validation below

        int n = count ?? 1;
        DiceRules.Validate(n, faces, validation);
        return new Token(Kind.Dice, countText + "d" + facesText, Dice: new DiceExpr(n, faces, false));
    }

    // ---- Recursive descent parser ----------------------------------------
    // expr  := term (('+' | '-') term)*
    // term  := unary (('*' | '/') unary)*
    // unary := '-' unary | primary
    // primary := NUMBER | DICE | SYMBOL | '(' expr ')'

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _pos;

        public Parser(List<Token> tokens) => _tokens = tokens;

        private Token Peek => _tokens[_pos];
        private Token Next() => _tokens[_pos++];

        public Expr ParseAll()
        {
            if (Peek.Kind == Kind.End)
                throw new DiceException("Nothing to roll.");
            var e = ParseExpr();
            if (Peek.Kind == Kind.RParen)
                throw new DiceException("Unmatched ')'.");
            if (Peek.Kind != Kind.End)
                throw new DiceException($"Unexpected '{Peek.Text}'. Missing an operator?");
            return e;
        }

        private Expr ParseExpr()
        {
            var left = ParseTerm();
            while (Peek.Kind is Kind.Plus or Kind.Minus)
            {
                char op = Next().Kind == Kind.Plus ? '+' : '-';
                left = new BinaryExpr(op, left, ParseTerm());
            }
            return left;
        }

        private Expr ParseTerm()
        {
            var left = ParseUnary();
            while (Peek.Kind is Kind.Star or Kind.Slash)
            {
                char op = Next().Kind == Kind.Star ? '*' : '/';
                left = new BinaryExpr(op, left, ParseUnary());
            }
            return left;
        }

        private Expr ParseUnary()
        {
            if (Peek.Kind == Kind.Minus)
            {
                Next();
                return new NegateExpr(ParseUnary());
            }
            return ParsePrimary();
        }

        private Expr ParsePrimary()
        {
            var t = Next();
            switch (t.Kind)
            {
                case Kind.Number: return new NumberExpr(t.Value);
                case Kind.Dice: return t.Dice!;
                case Kind.Symbol: return new SymbolExpr(t.Text);
                case Kind.LParen:
                    if (Peek.Kind == Kind.RParen)
                        throw new DiceException("Empty parentheses.");
                    var inner = ParseExpr();
                    if (Next().Kind != Kind.RParen)
                        throw new DiceException("Missing ')'.");
                    return new GroupExpr(inner);
                case Kind.End:
                    throw new DiceException("Expression ends too soon.");
                default:
                    throw new DiceException($"Unexpected '{t.Text}'.");
            }
        }
    }
}
