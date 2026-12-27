using System.Globalization;
using System.Text.RegularExpressions;

namespace TheSailOS.Core.Processes;

/// <summary>A piece of hardware the kernel has found.</summary>
/// <param name="Path">Where it is, for example <c>pci:0000:00:02.0</c>.</param>
/// <param name="Description">The numbers it tells about itself.</param>
/// <param name="Kind">What it is for.</param>
/// <param name="State">Whether it can be used.</param>
/// <param name="Driver">Who takes care of it, or who has refused.</param>
/// <param name="Reason">Why it was refused.</param>
public sealed partial record DeviceEntry(string Path, string Description, DeviceKind Kind, DeviceState State, string? Driver = null, string? Reason = null)
{
    private const string PciBus = "pci";
    private const string UsbBus = "usb";

    /// <summary>The makers one meets most often. The others are shown with their number.</summary>
    private static readonly Dictionary<int, string> s_pciMakers = new()
    {
        [0x1002] = "AMD", [0x1022] = "AMD", [0x106B] = "Apple", [0x10DE] = "NVIDIA", [0x10EC] = "Realtek", [0x1106] = "VIA", [0x1217] = "O2 Micro",
        [0x1234] = "QEMU", [0x1274] = "Ensoniq", [0x12D8] = "Pericom", [0x14C3] = "MediaTek", [0x14E4] = "Broadcom", [0x144D] = "Samsung", [0x15AD] = "VMware",
        [0x15B7] = "SanDisk", [0x168C] = "Qualcomm", [0x1912] = "Renesas", [0x1AF4] = "Virtio", [0x1B21] = "ASMedia", [0x1B36] = "QEMU", [0x1C5C] = "SK hynix",
        [0x2646] = "Kingston", [0x80EE] = "VirtualBox", [0x8086] = "Intel",
    };

    private static readonly Dictionary<int, string> s_usbMakers = new()
    {
        [0x03F0] = "HP", [0x045E] = "Microsoft", [0x046D] = "Logitech", [0x046A] = "Cherry", [0x0461] = "Primax", [0x04F2] = "Chicony", [0x05AC] = "Apple",
        [0x0627] = "QEMU", [0x0781] = "SanDisk", [0x090C] = "Silicon Motion", [0x0951] = "Kingston", [0x0E0F] = "VMware", [0x13FE] = "Phison", [0x1532] = "Razer",
        [0x17EF] = "Lenovo", [0x413C] = "Dell", [0x46F4] = "QEMU", [0x8564] = "Transcend",
    };

    /// <summary>Who has made it, as far as it is known.</summary>
    public string? Maker =>
        IdPattern().Match(Description) is { Success: true } id && int.TryParse(id.ValueSpan[..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int maker)
            ? (IsOn(UsbBus) ? s_usbMakers : s_pciMakers).GetValueOrDefault(maker)
            : null;

    /// <summary>The numbers of the maker and the model, which one can look up.</summary>
    public string? Id => IdPattern().Match(Description) is { Success: true } id ? id.Value : null;

    /// <summary>Whether somebody who looks for a fault should see it: it could do something, and does not.</summary>
    public bool IsMissed => State != DeviceState.Works && Kind != DeviceKind.Board;

    /// <summary>What the numbers of the class of a device mean.</summary>
    public static DeviceKind Classify(string bus, string description)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(description);

        return bus switch
        {
            PciBus when ClassPattern().Match(description) is { Success: true } numbers => ClassifyPci(Parse(numbers, 1), Parse(numbers, 2)),

            // The class of the interface counts, which is the last one. That of the device is mostly empty.
            UsbBus when ClassPattern().Matches(description) is [.., var numbers] => (Parse(numbers, 1), Parse(numbers, 3)) switch
            {
                (0x03, 0x01) => DeviceKind.Keyboard,
                (0x03, 0x02) => DeviceKind.Mouse,
                (0x01, _) => DeviceKind.Sound,
                (0x08, _) => DeviceKind.Storage,
                (0x09, _) => DeviceKind.Usb,
                (0x02 or 0x0A or 0xE0, _) => DeviceKind.Network,
                _ => DeviceKind.Other,
            },
            "ps2" => description.Contains("kbd", StringComparison.Ordinal) ? DeviceKind.Keyboard : DeviceKind.Mouse,
            "platform" => DeviceKind.Board,
            "virtio" => description switch
            {
                _ when description.Contains("network", StringComparison.Ordinal) => DeviceKind.Network,
                _ when description.Contains("block", StringComparison.Ordinal) => DeviceKind.Storage,
                _ when description.Contains("gpu", StringComparison.OrdinalIgnoreCase) => DeviceKind.Display,
                _ => DeviceKind.Other,
            },
            _ => DeviceKind.Other,
        };
    }

    private static DeviceKind ClassifyPci(int group, int kind) => (group, kind) switch
    {
        (0x01, _) => DeviceKind.Storage,
        (0x02, _) or (0x0D, _) => DeviceKind.Network,
        (0x03, _) => DeviceKind.Display,
        (0x04, 0x01 or 0x03) => DeviceKind.Sound,
        (0x0C, 0x03) => DeviceKind.Usb,

        // Bridges, timers, encryption, sensors.
        (0x05 or 0x06 or 0x08 or 0x0B or 0x0C or 0x10 or 0x11, _) => DeviceKind.Board,
        _ => DeviceKind.Other,
    };

    private static int Parse(Match match, int group) => int.Parse(match.Groups[group].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private bool IsOn(string bus) => Path.StartsWith(bus + ":", StringComparison.Ordinal);

    [GeneratedRegex("^[0-9a-f]{4}:[0-9a-f]{4}")]
    private static partial Regex IdPattern();

    [GeneratedRegex("class ([0-9a-f]{2})\\.([0-9a-f]{2})\\.([0-9a-f]{2})")]
    private static partial Regex ClassPattern();
}
