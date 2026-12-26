namespace TheSailOS.Core.Applications.Sheets;

/// <param name="Kind">What it is.</param>
/// <param name="Text">How it is written; for a text without its quotes.</param>
/// <param name="Start">Its place in the formula.</param>
/// <param name="Length">How long it is there.</param>
internal readonly record struct FormulaToken(FormulaTokenKind Kind, string Text, int Start, int Length)
{
    private static readonly string[] s_longSigns = ["<=", ">=", "<>"];

    /// <summary>Takes a formula without its = apart.</summary>
    /// <returns><see langword="null"/> if there is something that belongs into no formula.</returns>
    public static List<FormulaToken>? Split(string formula)
    {
        var tokens = new List<FormulaToken>();
        int position = 0;
        while (position < formula.Length)
        {
            char next = formula[position];
            int start = position;
            if (char.IsWhiteSpace(next))
            {
                position++;
                continue;
            }

            if (next == '"')
            {
                int end = position + 1;
                while (end < formula.Length && (formula[end] != '"' || (end + 1 < formula.Length && formula[end + 1] == '"')))
                {
                    // Two quotes stand for one.
                    end += formula[end] == '"' ? 2 : 1;
                }

                if (end >= formula.Length)
                {
                    return null;
                }

                position = end + 1;
                tokens.Add(new FormulaToken(FormulaTokenKind.Text, formula[(start + 1)..end].Replace("\"\"", "\"", StringComparison.Ordinal), start, position - start));
            }
            else if (char.IsAsciiDigit(next) || next == '.')
            {
                while (position < formula.Length && (char.IsAsciiDigit(formula[position]) || formula[position] == '.'))
                {
                    position++;
                }

                tokens.Add(new FormulaToken(FormulaTokenKind.Number, formula[start..position], start, position - start));
            }
            else if (char.IsAsciiLetter(next) || next == '$')
            {
                while (position < formula.Length && (char.IsAsciiLetterOrDigit(formula[position]) || formula[position] == '$'))
                {
                    position++;
                }

                string word = formula[start..position];
                bool isCell = CellAddress.TryParse(word, out _) && (position == formula.Length || formula[position] != '(');
                tokens.Add(new FormulaToken(isCell ? FormulaTokenKind.Cell : FormulaTokenKind.Name, word, start, position - start));
            }
            else
            {
                string? sign = s_longSigns.FirstOrDefault(sign => string.CompareOrdinal(formula, start, sign, 0, sign.Length) == 0)
                    ?? ("+-*/^&=<>(),;:%".Contains(next, StringComparison.Ordinal) ? next.ToString() : null);
                if (sign is null)
                {
                    return null;
                }

                position += sign.Length;
                tokens.Add(new FormulaToken(FormulaTokenKind.Sign, sign, start, sign.Length));
            }
        }

        tokens.Add(new FormulaToken(FormulaTokenKind.End, "", formula.Length, 0));
        return tokens;
    }
}
