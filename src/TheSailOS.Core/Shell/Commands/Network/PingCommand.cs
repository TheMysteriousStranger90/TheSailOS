using System.Net;
using TheSailOS.Core.Network;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class PingCommand(INetworkControl network) : IShellCommand
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(2);

    public string Name => "ping";

    public IReadOnlyList<string> OtherNames => ["nettest"];

    public string Summary => "Checks whether another machine answers";

    public string Usage => "ping [-n number of tries, 4 by default] <name or address>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "n", out CommandOptions? options)
            || options.Operands.Count != 1
            || !options.TryGetCount('n', 4, out int count)
            || count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        (string name, Func<TimeSpan?> ask) = Prepare(options.Operands[0]);
        int answers = 0;
        for (int i = 0; i < count; i++)
        {
            context.Terminal.ThrowIfInterrupted();
            if (ask() is { } time)
            {
                answers++;
                context.Output.WriteLine($"{name} answered in {(time.TotalMilliseconds < 10 ? "less than 10" : time.TotalMilliseconds.ToString("F0", global::System.Globalization.CultureInfo.InvariantCulture))} ms");
            }
            else
            {
                context.Output.WriteLine($"{name} did not answer");
            }
        }

        context.Output.WriteLine($"{answers} of {count} answered");
        return answers > 0 ? ExitCode.Success : ExitCode.Failure;
    }

    private (string Name, Func<TimeSpan?> Ask) Prepare(string target)
    {
        if (Address6Text.IsCandidate(target))
        {
            return Address6Text.TryParse(target, out byte[]? address6)
                ? (Address6Text.Format(address6), () => network.Ping6(address6, s_timeout))
                : throw new ArgumentException($"'{target}' is no IPv6 address.");
        }

        IPAddress address = HostName.Resolve(target);
        return (address.ToString(), () => network.Ping(address, s_timeout));
    }
}
