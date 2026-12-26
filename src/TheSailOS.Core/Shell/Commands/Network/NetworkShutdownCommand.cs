using TheSailOS.Core.Network;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class NetworkShutdownCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "netshutdown";

    public string Summary => "Turns the network off, like 'netconfig off'";

    public string Usage => "netshutdown";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return NetworkConfigureCommand.Apply(runtime, new NetworkSettings(NetworkMode.Off, Card: runtime.Network.Settings.Card), context);
    }
}
