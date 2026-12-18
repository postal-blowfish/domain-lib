namespace Domain.Dice;

/// <summary>Parsed roll expression (the part before any "| target").</summary>
public abstract record Expr;

public sealed record NumberExpr(int Value) : Expr;

/// <summary>A dice term. Percentile dice (d%) always have Count 1 and Faces 100.</summary>
public sealed record DiceExpr(int Count, int Faces, bool IsPercentile) : Expr;

/// <summary>A named value such as TAL, looked up at roll time.</summary>
public sealed record SymbolExpr(string Name) : Expr;

public sealed record NegateExpr(Expr Operand) : Expr;

public sealed record BinaryExpr(char Op, Expr Left, Expr Right) : Expr;

/// <summary>Parentheses as written, kept so the full output can show them.</summary>
public sealed record GroupExpr(Expr Inner) : Expr;
