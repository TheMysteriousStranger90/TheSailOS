using System.Globalization;

namespace TheSailOS.Core.Applications.Sheets;

/// <summary>A cell of a sheet, counted from 0. People write <c>B3</c>.</summary>
public readonly record struct CellAddress(int Column, int Row)
{
    private const int Letters = 26;

    /// <summary>A, B, ... Z, AA, AB and so on.</summary>
    public static string GetColumnName(int column) =>
        column < Letters ? ((char)('A' + column)).ToString() : GetColumnName((column / Letters) - 1) + (char)('A' + (column % Letters));

    /// <param name="text">For example <c>B3</c> or <c>$b$3</c>.</param>
    /// <param name="address">The cell. It may lie outside of the sheet.</param>
    public static bool TryParse(ReadOnlySpan<char> text, out CellAddress address)
    {
        address = default;
        int position = text.StartsWith("$") ? 1 : 0;
        int column = 0;
        int start = position;
        while (position < text.Length && char.IsAsciiLetter(text[position]) && position - start < 3)
        {
            column = (column * Letters) + char.ToUpperInvariant(text[position++]) - 'A' + 1;
        }

        if (position == start)
        {
            return false;
        }

        position += position < text.Length && text[position] == '$' ? 1 : 0;
        if (!int.TryParse(text[position..], NumberStyles.None, CultureInfo.InvariantCulture, out int row) || row == 0)
        {
            return false;
        }

        address = new CellAddress(column - 1, row - 1);
        return true;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{GetColumnName(Column)}{Row + 1}");
}
