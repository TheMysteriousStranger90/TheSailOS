namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>Why nobody watches the desktop any more. The page has a text for each number.</summary>
public enum ScreenEnd
{
    None = 0,

    /// <summary>The desktop was left for a text console, or has not started.</summary>
    NoDesktop = 1,

    /// <summary>Another user is working at the machine.</summary>
    OtherUser = 2,

    /// <summary>The same user has opened the desktop in another browser.</summary>
    Replaced = 3,

    /// <summary>Somebody has pressed "Disconnect".</summary>
    Disconnected = 4,

    /// <summary>Nothing has happened for too long.</summary>
    Idle = 5,
}
