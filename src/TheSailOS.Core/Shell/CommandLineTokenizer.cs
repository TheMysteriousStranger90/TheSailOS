using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace TheSailOS.Core.Shell;

/// <summary>
/// Splits a command line into tokens. Double quotes keep spaces and allow \" and \\,
/// single quotes keep everything as typed, and a backslash outside quotes escapes one character.
/// </summary>
public static class CommandLineTokenizer
{
    public static bool TryTokenize(
        string line,
        out IReadOnlyList<string> tokens,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(line);

        var result = new List<string>();
        var current = new StringBuilder();
        bool insideToken = false;
        char quote = '\0';

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '\\' && quote != '\'')
            {
                if (i + 1 == line.Length)
                {
                    return Fail("Nothing follows the final \\.", out tokens, out error);
                }

                char next = line[i + 1];
                bool escapes = quote == '\0' || next is '"' or '\\';
                current.Append(escapes ? next : c);
                i += escapes ? 1 : 0;
                insideToken = true;
            }
            else if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c is '"' or '\'')
            {
                quote = c;
                insideToken = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (insideToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    insideToken = false;
                }
            }
            else
            {
                current.Append(c);
                insideToken = true;
            }
        }

        if (quote != '\0')
        {
            return Fail($"Missing closing {quote}.", out tokens, out error);
        }

        if (insideToken)
        {
            result.Add(current.ToString());
        }

        tokens = result;
        error = null;
        return true;
    }

    private static bool Fail(string message, out IReadOnlyList<string> tokens, out string error)
    {
        tokens = [];
        error = message;
        return false;
    }
}
