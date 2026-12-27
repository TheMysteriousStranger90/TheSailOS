using System.Net;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network;
using TheSailOS.Desktop.Panels;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class NetworkSection : SettingsSection
{
    public NetworkSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new InfoRow(static texts => texts.Settings.NetworkState, () => NetworkPanelViewModel.Describe(Context, Status)));

        // ToString: the kernel cannot print an address inside an interpolated string.
        AddAddress(static texts => new SettingText(texts.Address), static status => status.Address?.ToString());
        AddAddress(static texts => texts.Settings.Mask, static status => status.Mask?.ToString());
        AddAddress(static texts => new SettingText(texts.Gateway), static status => status.Gateway?.ToString());
        AddAddress(static texts => texts.Settings.NameServer, static status => string.Join(", ", status.NameServers.Select(static server => server.ToString())));
        AddAddress(static texts => texts.Settings.HardwareAddress, static status => status.HardwareAddress);
        Add(new InfoRow(static texts => texts.Settings.LocalAddress6, () => Runtime.NetworkControl.GetCards().FirstOrDefault(static card => card.IsUsed)?.LocalAddress6 ?? "—"));
        IReadOnlyList<NetworkCard> cards = Runtime.NetworkControl.GetCards();
        if (cards.Count > 1)
        {
            Add(new ChoiceRow(
                static texts => texts.Settings.NetworkCard,
                [
                    .. cards.Select((card, index) => new OptionViewModel(
                        $"card-{index + 1}",
                        () => $"{index + 1}. {card.Name} {card.HardwareAddress}",
                        () => Runtime.NetworkControl.GetCards().Any(other => other.IsUsed && other.HardwareAddress == card.HardwareAddress),
                        () => ConnectAsync(Runtime.Network.Settings with { Card = card.HardwareAddress }))),
                ])
            {
                IsSystem = true,
            });
        }

        Add(new ToggleRow(static texts => texts.Settings.NetworkOn, () => Runtime.IsNetworkOn, isOn => Owner.RunSystemAsync(administrator =>
        {
            Runtime.SwitchNetwork(isOn);
            Runtime.System.Log.Write(EventLevel.Info, administrator, $"Network switched {(isOn ? "on" : "off")}");
        }))
        {
            IsSystem = true,
        });
        Add(new ButtonRow(
            static texts => texts.Settings.AutomaticAddress,
            new RowButton("dhcp", () => Texts.Use, () => ConnectAsync(new NetworkSettings(NetworkMode.Automatic, Card: Runtime.Network.Settings.Card))))
        {
            IsSystem = true,
        });
        Add(new FormRow(
            static texts => texts.Settings.FixedAddress,
            () => Texts.Use,
            ConnectAsync,
            CreateField("address", () => Context.Texts.Address),
            CreateField("mask", () => Texts.Mask.Title),
            CreateField("gateway", () => Context.Texts.Gateway),
            CreateField("name-server", () => Texts.NameServer.Title))
        {
            IsSystem = true,
        });
    }

    private NetworkStatus Status => Runtime.NetworkControl.GetStatus();

    private static FieldViewModel CreateField(string id, Func<string> label) => new(id, label) { Width = 150, IsKept = true };

    private void AddAddress(Func<Localization.TextSet, SettingText> text, Func<NetworkStatus, string?> read) =>
        Add(new InfoRow(text, () => read(Status) is { Length: > 0 } address ? address : "—"));

    private async Task<string?> ConnectAsync(IReadOnlyList<string> fields)
    {
        IPAddress? server = null;
        bool isValid = AddressText.TryParse(fields[0], out IPAddress? address)
            & AddressText.TryParse(fields[1], out IPAddress? mask)
            & AddressText.TryParse(fields[2], out IPAddress? gateway)
            & (fields[3].Length == 0 || AddressText.TryParse(fields[3], out server));
        return !isValid ? Texts.AddressInvalid
            : await ConnectAsync(new NetworkSettings(NetworkMode.Fixed, address, mask, gateway, server, Runtime.Network.Settings.Card)) ? null
            : Owner.TakeMessage();
    }

    private Task<bool> ConnectAsync(NetworkSettings settings) => Owner.RunSystemAsync(administrator =>
    {
        Runtime.Network.Change(settings);
        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Network settings changed: {settings.Mode}");
        if (!Runtime.IsNetworkOn)
        {
            Runtime.SwitchNetwork(isOn: true);
        }
    });
}
