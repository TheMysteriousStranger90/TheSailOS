namespace TheSailOS.Core.Processes;

/// <summary>Whether a piece of hardware can be used.</summary>
public enum DeviceState
{
    Works,

    /// <summary>No driver knows it.</summary>
    NoDriver,

    /// <summary>A driver knows it, but could not or did not want to use it.</summary>
    Refused,
}
