using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Applications.Sheets;

/// <summary>A formula that was read, for example <c>=SUM(A1:A9) * 2</c>.</summary>
internal sealed class Formula
{
    /// <summary>Limits the recursion: a stack of the kernel has no guard at its end.</summary>
    private const int MaximumDepth = 40;
    private const int MaximumLength = 2000;

    /// <summary>From the weakest to the strongest.</summary>
    private static readonly string[][] s_ranks = [["=", "<>", "<", ">", "<=", ">="], ["&"], ["+", "-"], ["*", "/"]];

    private readonly List<FormulaToken> _tokens;
    private readonly List<CellRange> _references = [];
    private int _position;
    private int _depth;

    private Formula(List<FormulaToken> tokens) => _tokens = tokens;

    /// <summary>The formula, or a constant with the error.</summary>
    public FormulaNode Root { get; private set; } = new FormulaNode.Constant(SheetValue.Of(SheetError.Syntax));

    /// <summary>All cells whose values it needs.</summary>
    public IReadOnlyList<CellRange> References => _references;

    private FormulaToken Next => _tokens[_position];

    /// <param name="text">The formula with its =.</param>
    public static Formula Parse(string text)
    {
        List<FormulaToken>? tokens = text.Length > MaximumLength ? null : FormulaToken.Split(text[1..]);
        var formula = new Formula(tokens ?? []);
        if (tokens is not null)
        {
            try
            {
                FormulaNode root = formula.ParseChain(0);
                formula.Root = formula.Next.Kind == FormulaTokenKind.End && root is not FormulaNode.Range ? root : throw new FormatException();
            }
            catch (FormatException)
            {
                formula._references.Clear();
            }
        }

        return formula;
    }

    /// <summary>Moves the cells of a formula, as when it is copied to another place. Those with a $ stay.</summary>
    public static string Shift(string text, int columns, int rows)
    {
        if (!text.StartsWith('=') || FormulaToken.Split(text[1..]) is not { } tokens)
        {
            return text;
        }

        var result = new StringBuilder(text);
        foreach (FormulaToken token in tokens.Where(token => token.Kind == FormulaTokenKind.Cell).Reverse())
        {
            _ = CellAddress.TryParse(token.Text, out CellAddress address);
            bool keepsColumn = token.Text[0] == '$';
            bool keepsRow = token.Text.LastIndexOf('$') > 0;
            int column = address.Column + (keepsColumn ? 0 : columns);
            int row = address.Row + (keepsRow ? 0 : rows);
            string shifted = column < 0 || row < 0
                ? "#REF"
                : $"{(keepsColumn ? "$" : "")}{CellAddress.GetColumnName(column)}{(keepsRow ? "$" : "")}{(row + 1).ToString(CultureInfo.InvariantCulture)}";
            result.Remove(token.Start + 1, token.Length).Insert(token.Start + 1, shifted);
        }

        return result.ToString();
    }

    private bool TakeSign(string sign)
    {
        bool isThere = Next.Kind == FormulaTokenKind.Sign && Next.Text == sign;
        _position += isThere ? 1 : 0;
        return isThere;
    }

    private void Expect(string sign)
    {
        if (!TakeSign(sign))
        {
            throw new FormatException();
        }
    }

    private FormulaNode ParseChain(int rank)
    {
        if (rank == s_ranks.Length)
        {
            return ParseSign();
        }

        if (rank == 0 && ++_depth > MaximumDepth)
        {
            throw new FormatException();
        }

        FormulaNode first = ParseChain(rank + 1);
        List<(string, FormulaNode)>? rest = null;
        while (Next.Kind == FormulaTokenKind.Sign && s_ranks[rank].Contains(Next.Text))
        {
            string sign = Next.Text;
            _position++;
            (rest ??= []).Add((sign, ParseChain(rank + 1)));
        }

        _depth -= rank == 0 ? 1 : 0;
        return rest is null ? first : new FormulaNode.Chain(first, rest);
    }

    private FormulaNode ParseSign()
    {
        bool isNegative = false;
        while (Next is { Kind: FormulaTokenKind.Sign, Text: "-" or "+" })
        {
            isNegative ^= Next.Text == "-";
            _position++;
        }

        FormulaNode node = ParsePower();
        return isNegative ? new FormulaNode.Negation(node) : node;
    }

    private FormulaNode ParsePower()
    {
        FormulaNode node = ParseOperand();
        while (TakeSign("%"))
        {
            node = new FormulaNode.Percent(node);
        }

        if (!TakeSign("^"))
        {
            return node;
        }

        if (++_depth > MaximumDepth)
        {
            throw new FormatException();
        }

        // From right to left, as in mathematics.
        node = new FormulaNode.Chain(node, [("^", ParseSign())]);
        _depth--;
        return node;
    }

    private FormulaNode ParseOperand()
    {
        FormulaToken token = Next;
        _position += token.Kind == FormulaTokenKind.End ? 0 : 1;
        switch (token.Kind)
        {
            case FormulaTokenKind.Number when double.TryParse(token.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number):
                return new FormulaNode.Constant(SheetValue.Of(number));

            case FormulaTokenKind.Text:
                return new FormulaNode.Constant(SheetValue.Of(token.Text));

            case FormulaTokenKind.Cell:
                _ = CellAddress.TryParse(token.Text, out CellAddress address);
                CellAddress end = address;
                bool isRange = TakeSign(":");
                if (isRange)
                {
                    end = Next.Kind == FormulaTokenKind.Cell && CellAddress.TryParse(Next.Text, out CellAddress last) ? last : throw new FormatException();
                    _position++;
                }

                var range = new CellRange(address, end);
                if (!Sheet.Contains(range.Last))
                {
                    return new FormulaNode.Constant(SheetValue.Of(SheetError.Reference));
                }

                _references.Add(range);
                return isRange ? new FormulaNode.Range(range) : new FormulaNode.Cell(address);

            case FormulaTokenKind.Name when Next is { Kind: FormulaTokenKind.Sign, Text: "(" }:
                return ParseCall(token.Text);

            case FormulaTokenKind.Name:
                return token.Text.ToUpperInvariant() switch
                {
                    "TRUE" => new FormulaNode.Constant(SheetValue.Of(true)),
                    "FALSE" => new FormulaNode.Constant(SheetValue.Of(false)),
                    "PI" => new FormulaNode.Constant(SheetValue.Of(Math.PI)),
                    _ => new FormulaNode.Constant(SheetValue.Of(SheetError.Name)),
                };

            case FormulaTokenKind.Sign when token.Text == "(":
                FormulaNode inner = ParseChain(0);
                Expect(")");
                return inner;

            default:
                throw new FormatException();
        }
    }

    private FormulaNode.Call ParseCall(string name)
    {
        _position++;
        var arguments = new List<FormulaNode>();
        if (!TakeSign(")"))
        {
            do
            {
                arguments.Add(ParseChain(0));
            }
            while (TakeSign(",") || TakeSign(";"));
            Expect(")");
        }

        return new FormulaNode.Call(name.ToUpperInvariant(), arguments);
    }
}
