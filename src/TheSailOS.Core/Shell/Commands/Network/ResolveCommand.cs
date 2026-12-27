using System.Net;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class ResolveCommand : IShellCommand
{
    public string Name => "dns";

    public IReadOnlyList<string> OtherNames => ["nslookup"];

    public string Summary => "Finds the addresses for a name";

    public string Usage => "dns <name>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        foreach (IPAddress address in HostName.ResolveAll(name))
        {
            context.Output.WriteLine(address);
        }

        return ExitCode.Success;
    }
}
