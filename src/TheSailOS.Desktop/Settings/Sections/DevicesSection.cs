using TheSailOS.Core.Processes;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>The hardware and its drivers. What does not work comes first, because that is what one looks for.</summary>
public sealed class DevicesSection : SettingsSection
{
    private readonly HeadingRow _missed;
    private readonly HeadingRow _working;
    private readonly HeadingRow _board;

    public DevicesSection(SettingsViewModel owner)
        : base(owner)
    {
        _missed = Add(new HeadingRow(static texts => texts.Settings.DevicesMissed));
        _working = Add(new HeadingRow(static texts => texts.Settings.DevicesWorking));
        _board = Add(new HeadingRow(static texts => texts.Settings.DevicesBoard));
        Refresh();
    }

    public override void Refresh()
    {
        IReadOnlyList<DeviceEntry> devices = Runtime.Probe.GetDevices();
        Show(_missed, devices.Where(static device => device.IsMissed));
        Show(_working, devices.Where(static device => device is { State: DeviceState.Works, Kind: not DeviceKind.Board }).OrderBy(static device => device.Kind));
        Show(_board, devices.Where(static device => device.Kind == DeviceKind.Board));
        base.Refresh();
    }

    private void Show(HeadingRow heading, IEnumerable<DeviceEntry> devices)
    {
        DeviceEntry[] shown = [.. devices];
        Sync(heading, $"{Context.Texts.Code} {string.Join('\n', shown.Select(static device => $"{device.Path} {device.State} {device.Description}"))}", () =>
            shown.Length == 0 ? [new InfoRow(static _ => new SettingText("—"), static () => "")] : shown.Select(CreateRow));
    }

    private InfoRow CreateRow(DeviceEntry device) => new(
        texts => new SettingText(
            $"{texts.Settings.DeviceKinds[(int)device.Kind]} {device.Maker}".TrimEnd(),
            device.Reason is { } reason ? $"{device.Path}, {device.Id}. {reason}" : $"{device.Path}, {device.Id ?? device.Description}"),
        () => device.Driver ?? Texts.NoDriver);
}
