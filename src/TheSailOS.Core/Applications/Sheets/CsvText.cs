using System.Text;

namespace TheSailOS.Core.Applications.Sheets;

/// <summary>Tables as text, one line for each row, as other programs read and write them.</summary>
public static class CsvText
{
    private static readonly char[] s_separators = [',', ';', '\t'];

    /// <summary>The separator is a comma, a semicolon or a tab, whatever the first line has most of.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        char separator = FindSeparator(text);
        var rows = new List<IReadOnlyList<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool isQuoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char next = text[i];
            if (isQuoted)
            {
                if (next != '"')
                {
                    field.Append(next);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    // Two quotes stand for one.
                    field.Append('"');
                    i++;
                }
                else
                {
                    isQuoted = false;
                }
            }
            else if (next == '"' && field.Length == 0)
            {
                isQuoted = true;
            }
            else if (next == separator)
            {
                EndField();
            }
            else if (next == '\n')
            {
                EndRow();
            }
            else if (next != '\r')
            {
                field.Append(next);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            EndRow();
        }

        return rows;

        void EndField()
        {
            row.Add(field.ToString());
            field.Clear();
        }

        void EndRow()
        {
            EndField();
            rows.Add([.. row]);
            row.Clear();
        }
    }

    public static string Format(IReadOnlyList<IReadOnlyList<string>> rows, char separator = ',')
    {
        ArgumentNullException.ThrowIfNull(rows);
        return string.Concat(rows.Select(row => string.Join(separator, row.Select(field => Quote(field, separator))) + "\n"));
    }

    private static string Quote(string field, char separator) =>
        field.AsSpan().IndexOfAny([separator, '"', '\n', '\r']) >= 0 || field.StartsWith(' ') || field.EndsWith(' ')
            ? $"\"{field.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : field;

    private static char FindSeparator(string text)
    {
        var counts = new int[s_separators.Length];
        bool isQuoted = false;
        foreach (char next in text)
        {
            if (next == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (!isQuoted && next == '\n')
            {
                break;
            }
            else if (!isQuoted && Array.IndexOf(s_separators, next) is >= 0 and int index)
            {
                counts[index]++;
            }
        }

        return s_separators[Array.IndexOf(counts, counts.Max())];
    }
}
