namespace TheSailOS.Core.Network;

public enum NetworkMode
{
    /// <summary>The address comes from a DHCP server.</summary>
    Automatic,

    /// <summary>The address was entered by hand.</summary>
    Fixed,

    Off,
}
