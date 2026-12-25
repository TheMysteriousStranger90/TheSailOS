using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class TestCommand(FileService files) : IShellCommand
{
    public string Name => "test";

    public IReadOnlyList<string> OtherNames => ["["];

    public string Summary => "Checks something for 'if' and 'while'";

    public string Usage => "test [!] -e|-f|-d <path> | -n|-z <text> | <a> =|!= <b> | <a> -eq|-ne|-lt|-le|-gt|-ge <b>; also [ ... ]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        List<string> arguments = [.. context.Arguments];
        if (arguments is [.., "]"])
        {
            arguments.RemoveAt(arguments.Count - 1);
        }

        bool isNegated = arguments.Count > 1 && arguments[0] == "!";
        if (isNegated)
        {
            arguments.RemoveAt(0);
        }

        bool? result = arguments.Count switch
        {
            0 => false,
            1 => arguments[0].Length > 0,
            2 => Check(arguments[0], arguments[1], context.Session),
            3 => Compare(arguments[0], arguments[1], arguments[2]),
            _ => null,
        };

        return result is null ? ExitCode.InvalidUsage : result != isNegated ? ExitCode.Success : ExitCode.Failure;
    }

    private bool? Check(string what, string value, ShellSession session) => what switch
    {
        "-n" => value.Length > 0,
        "-z" => value.Length == 0,
        "-e" => Find(value, session) is not null,
        "-f" => Find(value, session) is { IsDirectory: false },
        "-d" => Find(value, session) is { IsDirectory: true },
        _ => null,
    };

    private FileEntry? Find(string path, ShellSession session)
    {
        try
        {
            return files.GetEntry(session.Identity, session.Resolve(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool? Compare(string left, string sign, string right)
    {
        if (sign is "=" or "==" or "!=")
        {
            return left == right == (sign != "!=");
        }

        if (!long.TryParse(left, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long a)
            || !long.TryParse(right, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long b))
        {
            return null;
        }

        return sign switch
        {
            "-eq" => a == b,
            "-ne" => a != b,
            "-lt" => a < b,
            "-le" => a <= b,
            "-gt" => a > b,
            "-ge" => a >= b,
            _ => null,
        };
    }
}
