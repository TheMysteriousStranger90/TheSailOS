namespace TheSailOS.Core.Applications.Sheets;

/// <summary>A part of a formula.</summary>
internal abstract record FormulaNode
{
    internal sealed record Constant(SheetValue Value) : FormulaNode;

    internal sealed record Cell(CellAddress Address) : FormulaNode;

    /// <summary>Only allowed as an argument of a function.</summary>
    internal sealed record Range(CellRange Cells) : FormulaNode;

    internal sealed record Negation(FormulaNode Operand) : FormulaNode;

    internal sealed record Percent(FormulaNode Operand) : FormulaNode;

    /// <summary>Operators of the same rank from left to right. A list and not a tree, so that a long sum needs no deep recursion.</summary>
    internal sealed record Chain(FormulaNode First, IReadOnlyList<(string Operator, FormulaNode Operand)> Rest) : FormulaNode;

    internal sealed record Call(string Function, IReadOnlyList<FormulaNode> Arguments) : FormulaNode;
}
