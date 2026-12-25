using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ChecksumCommand(FileService files) : IShellCommand
{
    public string Name => "checksum";

    public IReadOnlyList<string> OtherNames => ["sha256sum"];

    public string Summary => "Prints the SHA-256 checksum of files";

    public string Usage => "checksum <file...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string name in context.Arguments)
        {
            byte[] contents = files.ReadAllBytes(context.Session.Identity, context.Session.Resolve(name));
            context.Output.WriteLine($"{Convert.ToHexStringLower(Sha256.Compute(contents))}  {name}");
        }

        return ExitCode.Success;
    }
}
