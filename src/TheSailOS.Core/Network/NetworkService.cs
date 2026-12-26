using System.Net;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network;

/// <summary>
/// Connects the machine with the settings in <c>/System/network.db</c>, in the background, so that a missing
/// DHCP server does not delay the start. It opens no port: the machine only asks, nobody can ask it.
/// </summary>
public sealed class NetworkService : SystemService
{
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan s_retryInterval = TimeSpan.FromSeconds(30);

    private readonly INetworkControl _control;
    private readonly EventLog _log;
    private readonly RecordFile _file;
    private volatile NetworkSettings _settings;
    private volatile NetworkSettings? _applied;

    public NetworkService(INetworkControl control, DiskStore store, EventLog log)
    {
        _control = control;
        _log = log;
        _file = new RecordFile(store, SailPath.Parse("/System/network.db"), "network 1");
        _settings = Load(_file.Load());
    }

    public override string Name => "network";

    public override string Description => "Connects to the network";

    public NetworkSettings Settings => _settings;

    /// <summary>Whether the current settings are in force.</summary>
    public bool IsApplied => ReferenceEquals(_applied, _settings);

    /// <summary>Saves new settings; the service applies them.</summary>
    public void Change(NetworkSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _file.Save([[settings.Mode.ToString(), Text(settings.Address), Text(settings.Mask), Text(settings.Gateway), Text(settings.NameServer), settings.Card ?? ""]]);
        _settings = settings;

        static string Text(IPAddress? address) => address?.ToString() ?? "";
    }

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);

        _applied = null;
        do
        {
            NetworkSettings settings = _settings;
            if (ReferenceEquals(_applied, settings))
            {
                continue;
            }

            // A card that was taken out is no reason to have no network.
            if (!_control.UseCard(settings.Card))
            {
                _control.UseCard(null);
            }

            if (_control.GetStatus() is { Device: not null, IsLinkUp: true } && TryApply(settings))
            {
                _applied = settings;
                _log.Write(EventLevel.Info, Identity.SystemName, settings.Mode == NetworkMode.Off
                    ? "Network turned off"
                    : $"Network connected as {_control.GetStatus().Address?.ToString()}");
            }
            else
            {
                WaitForRetry(process, settings);
            }
        }
        while (process.Sleep(s_checkInterval));
    }

    private bool TryApply(NetworkSettings settings)
    {
        _control.Disable();
        switch (settings)
        {
            case { Mode: NetworkMode.Off }:
                return true;

            case { Mode: NetworkMode.Fixed, Address: { } address, Mask: { } mask, Gateway: { } gateway }:
                bool isConfigured = _control.Configure(address, mask, gateway);
                _control.SetNameServers([settings.NameServer ?? gateway]);
                return isConfigured;

            default:
                bool hasAddress = _control.RequestAddress();
                if (hasAddress && settings.NameServer is { } server)
                {
                    _control.SetNameServers([server]);
                }

                return hasAddress;
        }
    }

    private void WaitForRetry(SailProcess process, NetworkSettings settings)
    {
        long end = Environment.TickCount64 + (long)s_retryInterval.TotalMilliseconds;
        while (Environment.TickCount64 < end && ReferenceEquals(settings, _settings) && process.Sleep(s_checkInterval))
        {
        }
    }

    private static NetworkSettings Load(IReadOnlyList<string[]>? records)
    {
        // Older files say nothing about the card.
        if (records is not [[var mode, var address, var mask, var gateway, var server, .. var rest]] || !Enum.TryParse(mode, out NetworkMode parsed))
        {
            return new NetworkSettings(NetworkMode.Automatic);
        }

        return new NetworkSettings(parsed, Parse(address), Parse(mask), Parse(gateway), Parse(server), rest is [{ Length: > 0 } card, ..] ? card : null);

        static IPAddress? Parse(string text) => IPAddress.TryParse(text, out IPAddress? result) ? result : null;
    }
}
