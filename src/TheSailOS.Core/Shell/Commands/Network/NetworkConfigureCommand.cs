using System.Globalization;
using System.Net;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class NetworkConfigureCommand(SystemRuntime runtime) : IShellCommand
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    public string Name => "netconfig";

    public string Summary => "Sets the address of this machine; the setting is kept";

    public string Usage => "netconfig dhcp [name server], or netconfig <address> <mask> <gateway> [name server], or netconfig card <number>, or netconfig off";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IReadOnlyList<string> arguments = context.Arguments;
        NetworkSettings current = runtime.Network.Settings;
        if (arguments is ["card", var number])
        {
            IReadOnlyList<NetworkCard> cards = runtime.NetworkControl.GetCards();
            return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index >= 1 && index <= cards.Count
                ? Apply(runtime, current with { Card = cards[index - 1].HardwareAddress }, context)
                : throw new ArgumentException("There is no such card. 'netstatus' shows them.");
        }

        var addresses = new List<IPAddress>();
        foreach (string argument in arguments.Skip(arguments is ["dhcp" or "off", ..] ? 1 : 0))
        {
            if (!HostName.TryParse(argument, out IPAddress? address))
            {
                return ExitCode.InvalidUsage;
            }

            addresses.Add(address);
        }

        NetworkSettings? settings = arguments switch
        {
            ["off"] => new NetworkSettings(NetworkMode.Off),
            ["dhcp", ..] when addresses.Count <= 1 => new NetworkSettings(NetworkMode.Automatic, NameServer: addresses.FirstOrDefault()),
            [_, _, _] or [_, _, _, _] when addresses.Count >= 3 =>
                new NetworkSettings(NetworkMode.Fixed, addresses[0], addresses[1], addresses[2], addresses.ElementAtOrDefault(3)),
            _ => null,
        };
        return settings is null ? ExitCode.InvalidUsage : Apply(runtime, settings with { Card = current.Card }, context);
    }

    /// <summary>Saves the settings and waits until the service has applied them.</summary>
    internal static int Apply(SystemRuntime runtime, NetworkSettings settings, CommandContext context)
    {
        runtime.Network.Change(settings);
        runtime.System.Log.Write(EventLevel.Info, context.Session.UserName, $"Network settings changed: {settings.Mode}");
        if (runtime.NetworkControl.GetStatus().Device is null)
        {
            context.Error.WriteLine("The settings are saved, but there is no network card.");
            return ExitCode.Failure;
        }

        if (!runtime.Services.IsRunning(runtime.Network.Name))
        {
            runtime.Services.Start(runtime.Network.Name);
        }

        long end = Environment.TickCount64 + (long)s_timeout.TotalMilliseconds;
        while (!runtime.Network.IsApplied)
        {
            context.Terminal.ThrowIfInterrupted();
            if (Environment.TickCount64 > end)
            {
                context.Error.WriteLine("The settings are saved, but there is no connection yet. The system goes on trying.");
                return ExitCode.Failure;
            }

            Thread.Sleep(50);
        }

        NetworkStatusCommand.Print(runtime.NetworkControl.GetStatus(), runtime.NetworkControl.GetCards(), context.Output);
        return ExitCode.Success;
    }
}
