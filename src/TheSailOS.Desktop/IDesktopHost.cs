using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop;

/// <summary>What the desktop needs from the kernel around it.</summary>
public interface IDesktopHost
{
    /// <summary>The pixels of the screen.</summary>
    (int Width, int Height) ScreenSize { get; }

    /// <summary>Whether there is a text console to go to.</summary>
    bool HasTextConsole { get; }

    /// <summary>Uses what concerns the whole screen and the devices: the scale, the colours, the mouse and its pointer.</summary>
    void Use(DesktopPreferences preferences);

    void ShowTextConsole();

    /// <summary>For the serial port, where the tests listen. Never contains what a user typed.</summary>
    void Log(string message);
}
