using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace TheSailOS.Core.Shell.Commands;

/// <summary>Separates options such as <c>-r</c> or <c>-n 5</c> from the other arguments. <c>--</c> ends the options.</summary>
internal sealed class CommandOptions
{
    private readonly Dictionary<char, string> _options = [];
    private readonly List<string> _operands = [];

    /// <summary>The arguments that are not options.</summary>
    public IReadOnlyList<string> Operands => _operands;

    /// <param name="arguments">The arguments of the command.</param>
    /// <param name="flags">Letters that stand alone; several can be written together, <c>-rn</c>.</param>
    /// <param name="valued">Letters that take the next argument.</param>
    /// <param name="options">The result.</param>
    /// <returns>False if an option is unknown or its value is missing.</returns>
    public static bool TryParse(IReadOnlyList<string> arguments, string flags, string valued, [NotNullWhen(true)] out CommandOptions? options)
    {
        var result = new CommandOptions();
        options = null;
        bool isOnlyOperands = false;
        for (int i = 0; i < arguments.Count; i++)
        {
            string argument = arguments[i];
            if (isOnlyOperands || argument.Length < 2 || argument[0] != '-')
            {
                result._operands.Add(argument);
            }
            else if (argument == "--")
            {
                isOnlyOperands = true;
            }
            else if (valued.Contains(argument[1], StringComparison.Ordinal))
            {
                // "-n5" and "-n 5"
                string? value = argument.Length > 2 ? argument[2..] : ++i < arguments.Count ? arguments[i] : null;
                if (value is null)
                {
                    return false;
                }

                result._options[argument[1]] = value;
            }
            else
            {
                foreach (char letter in argument.AsSpan(1))
                {
                    if (!flags.Contains(letter, StringComparison.Ordinal))
                    {
                        return false;
                    }

                    result._options[letter] = "";
                }
            }
        }

        options = result;
        return true;
    }

    /// <summary>Makes <c>-n 3</c> of <c>-3</c>, as many people write it.</summary>
    public static IReadOnlyList<string> ExpandCount(IReadOnlyList<string> arguments) =>
        arguments is [['-', .. { Length: > 0 } digits], ..] && digits.All(char.IsAsciiDigit) ? ["-n", digits, .. arguments.Skip(1)] : arguments;

    public bool Has(char letter) => _options.ContainsKey(letter);

    public string? Get(char letter) => _options.GetValueOrDefault(letter);

    /// <returns>False if the option is there but is not a number of at least 0.</returns>
    public bool TryGetCount(char letter, int fallback, out int value)
    {
        value = fallback;
        return Get(letter) is not { } text || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
