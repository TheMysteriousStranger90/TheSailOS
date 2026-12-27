using System.Globalization;
using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;
using TheSailOS.Core.Shell.Commands.Network;

namespace TheSailOS.Core.Time;

/// <summary>
/// Keeps the clock right with the help of a time server. Secure pages need it: with a wrong date no certificate is valid.
/// </summary>
public sealed class TimeService(SystemClock clock, INetworkControl network, EventLog log) : SystemService
{
    /// <summary>Asked one after the other until one answers.</summary>
    private static readonly string[] s_servers = ["time.cloudflare.com", "pool.ntp.org"];
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_interval = TimeSpan.FromHours(6);
    private static readonly TimeSpan s_retryInterval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(1);

    /// <summary>Smaller mistakes are not worth a write to the disk.</summary>
    private static readonly TimeSpan s_tolerance = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();

    public override string Name => "time";

    public override string Description => "Sets the clock with a time server";

    /// <summary>When the clock was compared with a server for the last time.</summary>
    public DateTimeOffset? LastSuccess { get; private set; }

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);

        long next = 0;
        do
        {
            if (clock.GetTimestamp() < next || network.GetStatus().Address is null)
            {
                continue;
            }

            bool isDone = false;
            foreach (string server in s_servers)
            {
                isDone = isDone || (!process.IsCancelled && TrySynchronize(server, process));
            }

            next = clock.GetTimestamp() + (long)((isDone ? s_interval : s_retryInterval).TotalSeconds * clock.TimestampFrequency);
        }
        while (process.Sleep(s_checkInterval));
    }

    /// <summary>Asks a server and corrects the clock.</summary>
    /// <param name="server">Its name or address.</param>
    /// <param name="port">Its port.</param>
    /// <param name="isCancelled">Whether to stop waiting.</param>
    /// <returns>What the clock was wrong by, or <see langword="null"/> without an answer.</returns>
    /// <exception cref="IOException">Nobody knows the name.</exception>
    public TimeSpan? Synchronize(string server, int port = TimeServer.DefaultPort, Func<bool>? isCancelled = null)
    {
        IPAddress address = HostName.Resolve(server);
        lock (_lock)
        {
            if (TimeServer.Ask(new IPEndPoint(address, port), s_timeout, isCancelled) is not { } time)
            {
                return null;
            }

            TimeSpan difference = time - clock.GetUtcNow();
            if (difference.Duration() >= s_tolerance)
            {
                clock.Correct(difference);
                log.Write(EventLevel.Info, Identity.SystemName, string.Create(
                    CultureInfo.InvariantCulture, $"The clock was corrected by {difference.TotalSeconds:F0} seconds"));
            }

            if (clock.FollowHardwareClock())
            {
                log.Write(EventLevel.Info, Identity.SystemName, string.Create(
                    CultureInfo.InvariantCulture, $"The hardware clock runs on local time: the time zone is {clock.Offset.TotalMinutes:+0;-0} minutes from UTC"));
            }

            LastSuccess = clock.GetUtcNow();
            return difference;
        }
    }

    private bool TrySynchronize(string server, SailProcess process)
    {
        try
        {
            return Synchronize(server, isCancelled: () => process.IsCancelled) is not null;
        }
        catch (Exception exception) when (exception is IOException or SocketException or ArgumentException or InvalidOperationException)
        {
            // Without the internet the clock goes on as it is.
            return false;
        }
    }
}
