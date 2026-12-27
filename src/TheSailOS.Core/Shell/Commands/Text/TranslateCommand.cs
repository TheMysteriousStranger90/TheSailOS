using System.Text;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class TranslateCommand : IShellCommand
{
    public string Name => "tr";

    public string Summary => "Replaces or deletes characters in piped text";

    public string Usage => "tr <characters such as a-z> <replacements such as A-Z>, or tr -d <characters>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "d", "", out CommandOptions? options)
            || options.Operands.Count != (options.Has('d') ? 1 : 2)
            || context.Input is null)
        {
            return ExitCode.InvalidUsage;
        }

        string from = ExpandRanges(options.Operands[0]);
        string to = options.Has('d') ? "" : ExpandRanges(options.Operands[1]);
        var result = new StringBuilder();
        foreach (char character in context.Input.ReadToEnd())
        {
            int index = from.IndexOf(character, StringComparison.Ordinal);
            if (index < 0)
            {
                result.Append(character);
            }
            else if (to.Length > 0)
            {
                // A shorter second set goes on with its last character.
                result.Append(to[Math.Min(index, to.Length - 1)]);
            }
        }

        context.Output.Write(result.ToString());
        return ExitCode.Success;
    }

    /// <summary>Writes out <c>a-z</c>, and the escapes for a line feed and a tab.</summary>
    private static string ExpandRanges(string text)
    {
        text = text.Replace("\\n", "\n", StringComparison.Ordinal).Replace("\\t", "\t", StringComparison.Ordinal);
        var result = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            if (i + 2 < text.Length && text[i + 1] == '-' && text[i] <= text[i + 2])
            {
                for (int code = text[i]; code <= text[i + 2]; code++)
                {
                    result.Append((char)code);
                }

                i += 2;
            }
            else
            {
                result.Append(text[i]);
            }
        }

        return result.ToString();
    }
}
