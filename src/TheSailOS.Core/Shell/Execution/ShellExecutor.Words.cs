using System.Globalization;
using System.Text;
using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Execution;

internal sealed partial class ShellExecutor
{
    private static readonly char[] s_spaces = [' ', '\t', '\n', '\r'];

    /// <summary>Replaces variables and substitutions, splits at the spaces they bring in, and finds files for patterns.</summary>
    private List<string> ExpandAll(IReadOnlyList<ShellWord> words, ShellTerminal terminal)
    {
        var result = new List<string>();
        foreach (ShellWord word in words)
        {
            foreach (string field in Split(word, terminal))
            {
                IReadOnlyList<string> names = FileNamePattern.IsPattern(field) ? FileNamePattern.Expand(field, files, session) : [];
                if (names.Count > 0)
                {
                    result.AddRange(names);
                }
                else
                {
                    result.Add(FileNamePattern.Unescape(field));
                }
            }
        }

        return result;
    }

    private List<(string Name, string Value)> ExpandAssignments(IReadOnlyList<Assignment> assignments, ShellTerminal terminal) =>
        [.. assignments.Select(assignment => (assignment.Name, string.Concat(assignment.Value.Parts.Select(part => GetText(part, terminal)))))];

    /// <summary>The words one typed word becomes, with quoted pattern characters escaped.</summary>
    private List<string> Split(ShellWord word, ShellTerminal terminal)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        bool hasCurrent = false;

        void Finish()
        {
            if (hasCurrent)
            {
                fields.Add(current.ToString());
                current.Clear();
                hasCurrent = false;
            }
        }

        foreach (WordPart part in word.Parts)
        {
            if (part is VariablePart { Name: "@", IsQuoted: true })
            {
                // "$@" is the only quoted thing that becomes several words: one for each argument.
                for (int i = 0; i < frame.Arguments.Count; i++)
                {
                    if (i > 0)
                    {
                        Finish();
                    }

                    current.Append(FileNamePattern.Quote(frame.Arguments[i]));
                    hasCurrent = true;
                }

                continue;
            }

            string text = GetText(part, terminal);
            if (part.IsQuoted || part is LiteralPart)
            {
                current.Append(part.IsQuoted ? FileNamePattern.Quote(text) : text);
                hasCurrent = true;
                continue;
            }

            string[] pieces = text.Split(s_spaces);
            for (int i = 0; i < pieces.Length; i++)
            {
                if (i > 0)
                {
                    Finish();
                }

                current.Append(pieces[i]);
                hasCurrent |= pieces[i].Length > 0;
            }
        }

        Finish();
        return fields;
    }

    private string GetText(WordPart part, ShellTerminal terminal) => part switch
    {
        LiteralPart literal => literal.Text,
        VariablePart variable => GetVariable(variable.Name),
        ArithmeticPart arithmetic => Arithmetic.Evaluate(arithmetic.Expression, GetVariable).ToString(CultureInfo.InvariantCulture),
        SubstitutionPart substitution => Substitute(substitution, terminal),
        _ => throw new InvalidOperationException($"{part.GetType().Name} has no text."),
    };

    private string Substitute(SubstitutionPart substitution, ShellTerminal terminal)
    {
        using var output = new OutputBuffer();
        ShellSession inner = session.Fork();
        interpreter.Run(
            substitution.Commands,
            terminal with { Output = output, IsInteractive = false },
            inner,
            CommandInterpreter.CreateFrame(frame.Name, frame.Arguments, frame));
        session.LastExitCode = inner.LastExitCode;
        return output.ToString().TrimEnd('\n', '\r');
    }

    private string GetVariable(string name) => name switch
    {
        "?" => session.LastExitCode.ToString(CultureInfo.InvariantCulture),
        "#" => frame.Arguments.Count.ToString(CultureInfo.InvariantCulture),
        "@" or "*" => string.Join(' ', frame.Arguments),
        "0" => frame.Name,
        [>= '1' and <= '9'] => frame.Arguments.ElementAtOrDefault(name[0] - '1') ?? "",
        "HOME" => session.Account.HomeDirectory.Value,
        "USER" => session.UserName,
        "PWD" => session.CurrentDirectory.Value,
        _ => session.Variables.GetValueOrDefault(name, ""),
    };
}
