namespace TheSailOS.Core.Processes;

/// <summary>What a piece of hardware is for.</summary>
public enum DeviceKind
{
    Other,

    /// <summary>A part of the mainboard. Most of them work without a driver.</summary>
    Board,
    Keyboard,
    Mouse,
    Display,
    Network,
    Storage,
    Sound,

    /// <summary>A port or a hub that other devices are connected to.</summary>
    Usb,
}
