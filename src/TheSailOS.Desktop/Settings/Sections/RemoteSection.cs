using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Network.Remote.Screen;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>The ways into this machine from others, and who uses them.</summary>
public sealed class RemoteSection : SettingsSection
{
    /// <summary>In the order of the fields.</summary>
    private static readonly string[] s_portSettings = ["remote.desktop-port", "remote.web-port", "remote.ftp-port", "remote.telnet-port"];

    private readonly HeadingRow _connections;

    /// <summary>Who has tried to get in concerns only those who can do something about it.</summary>
    private readonly HeadingRow? _attempts;

    public RemoteSection(SettingsViewModel owner)
        : base(owner)
    {
        AddServer(RemoteProtocol.Desktop, static texts => texts.Settings.RemoteDesktop);
        AddSwitch(static texts => texts.Settings.RemoteViewOnly, DesktopServer.ViewOnlySetting);
        AddServer(RemoteProtocol.Web, static texts => texts.Settings.RemoteWeb);
        AddServer(RemoteProtocol.Ftp, static texts => texts.Settings.RemoteFtp);
        AddServer(RemoteProtocol.Telnet, static texts => texts.Settings.RemoteTelnet);
        Add(new InfoRow(static texts => texts.Settings.RemoteAddresses, DescribeAddresses));
        AddSwitch(static texts => texts.Settings.RemoteLocalOnly, RemoteAccess.LocalOnlySetting);
        Add(new ToggleRow(static texts => texts.Settings.RemoteFtpEncrypted, () => Runtime.System.Settings[FtpServer.EncryptedSetting] == 1, ChangeEncryptionAsync) { IsSystem = true });
        AddNumber(static texts => texts.Settings.RemoteIdle, RemoteAccess.IdleSetting, [5, 10, 15, 30, 60, 120, 240, 480, 720], FormatMinutes);
        Add(new FormRow(
            static texts => texts.Settings.RemotePorts,
            () => Texts.Use,
            ChangePortsAsync,
            CreateField("port-desktop", "Desktop"),
            CreateField("port-web", "HTTPS"),
            CreateField("port-ftp", "FTP"),
            CreateField("port-telnet", "Telnet"))
        {
            IsSystem = true,
        });
        Add(new InfoRow(static texts => texts.Settings.RemoteFingerprint, () => FormatFingerprint(Runtime.Certificate.Fingerprint)));
        _connections = Add(new HeadingRow(static texts => new SettingText(texts.Settings.RemoteConnections)));
        if (Desktop.Session.Identity.IsAdministrator)
        {
            _attempts = Add(new HeadingRow(static texts => texts.Settings.RemoteLogins));
        }

        Refresh();
    }

    public override void Refresh()
    {
        IReadOnlyList<RemoteConnection> connections = GetConnections(Desktop);
        Sync(_connections, $"{Context.Texts.Code} {string.Join(' ', connections.Select(static connection => connection.Id))}", () => connections.Count == 0
            ? [new InfoRow(static texts => texts.Settings.RemoteNobody, static () => "")]
            : connections.Select(CreateRow));

        if (_attempts is not null)
        {
            // The rights may have been lost meanwhile.
            IReadOnlyList<RemoteAttempt> attempts = Desktop.Session.Identity.IsAdministrator ? Runtime.Remote.Attempts : [];
            Sync(_attempts, $"{Context.Texts.Code} {attempts.Count} {(attempts.Count > 0 ? attempts[0].Time.Ticks : 0)}", () => attempts.Take(10).Select(attempt => new InfoRow(
                _ => new SettingText($"{attempt.Protocol}, {attempt.Address}", FormatTime(attempt.Time)),
                () => attempt.UserName ?? Texts.RemoteRefused)));
        }

        base.Refresh();
    }

    /// <summary>What a user may see: administrators everybody, others themselves.</summary>
    internal static IReadOnlyList<RemoteConnection> GetConnections(Shell.DesktopViewModel desktop) =>
        [.. desktop.Context.Runtime.Remote.Connections.Where(connection => desktop.Session.Identity.IsAdministrator || desktop.Session.Identity.Is(connection.UserName))];

    private static string FormatFingerprint(string? fingerprint)
    {
        if (fingerprint is null)
        {
            return "—";
        }

        int half = (fingerprint.Length / 2) + 1;
        return $"{fingerprint[..half]}\n{fingerprint[half..]}";
    }

    private static FieldViewModel CreateField(string id, string label) => new(id, () => label) { Width = 90, IsKept = true };

    private string FormatTime(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, Runtime.Clock.LocalTimeZone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private void AddServer(RemoteProtocol protocol, Func<TextSet, SettingText> text)
    {
        RemoteServer server = Runtime.RemoteServers.Single(server => server.Protocol == protocol);
        Add(new ToggleRow(text, () => Runtime.Services.IsRunning(server.Name), isOn => SwitchAsync(server, isOn)) { IsSystem = true });
    }

    private async Task SwitchAsync(RemoteServer server, bool isOn)
    {
        if (isOn && server.Protocol == RemoteProtocol.Telnet && !await Desktop.Root.AskAsync(Texts.TelnetWarningTitle, Texts.TelnetWarning, Texts.TurnOnAnyway))
        {
            return;
        }

        await Owner.RunSystemAsync(administrator =>
        {
            Runtime.SwitchServer(server, isOn);
            Runtime.System.Log.Write(EventLevel.Info, administrator, $"Remote access with {server.Protocol} turned {(isOn ? "on" : "off")}");
        });
        Context.Host.Log($"settings remote {server.Name} {(isOn ? "on" : "off")}");
    }

    private async Task ChangeEncryptionAsync(bool isOn)
    {
        if (isOn || await Desktop.Root.AskAsync(Texts.FtpWarningTitle, Texts.FtpWarning, Texts.AllowAnyway))
        {
            await ChangeSetting(FtpServer.EncryptedSetting, isOn ? 1 : 0);
        }
    }

    private string DescribeAddresses()
    {
        string? address = Runtime.NetworkControl.GetStatus().Address?.ToString();
        string[] all =
        [
            .. Runtime.RemoteServers.Where(static server => server.Port > 0).OrderByDescending(static server => server.Protocol).Select(server => server.Protocol switch
            {
                RemoteProtocol.Desktop => $"https://{address}:{server.Port}",
                RemoteProtocol.Web => $"https://{address}{(server.Port == 443 ? "" : $":{server.Port}")}",
                RemoteProtocol.Ftp => $"ftp://{address}{(server.Port == 21 ? "" : $":{server.Port}")}",
                _ => $"telnet {address} {server.Port}",
            }),
        ];
        return address is null || all.Length == 0 ? "—" : string.Join('\n', all);
    }

    private ButtonRow CreateRow(RemoteConnection connection) => new(
        _ => new SettingText($"{connection.UserName}, {connection.Protocol}", $"{connection.Address}, {FormatTime(connection.Started)}"),
        new RowButton($"disconnect-{connection.Id}", () => Texts.Disconnect, () => DisconnectAsync(connection.Id)));

    private async Task DisconnectAsync(int id)
    {
        await Context.RunAsync("remote", () => Runtime.Remote.Disconnect(Desktop.Session.Identity, id));
        Refresh();
    }

    private async Task<string?> ChangePortsAsync(IReadOnlyList<string> fields)
    {
        // An empty field leaves the port as it is.
        (string Setting, string Text)[] ports =
        [
            .. s_portSettings.Zip(fields).Where(static pair => pair.Second.Trim().Length > 0),
        ];
        if (ports.Length == 0 || ports.Any(static pair => !int.TryParse(pair.Text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int port) || port is < 1 or > ushort.MaxValue))
        {
            return Texts.PortInvalid;
        }

        bool isDone = await Owner.RunSystemAsync(administrator =>
        {
            foreach ((string setting, string text) in ports)
            {
                Runtime.System.Settings.Set(setting, int.Parse(text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture), administrator);
                Runtime.System.Log.Write(EventLevel.Info, administrator, $"Setting {setting} = {text.Trim()}");
            }
        });
        return isDone ? null : Owner.TakeMessage();
    }
}
