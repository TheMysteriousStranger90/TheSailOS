using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop;

/// <summary>What the desktop needs from the kernel around it.</summary>
public interface IDesktopHost
{
    /// <summary>The pixels of the screen.</summary>
    (int Width, int Height) ScreenSize { get; }

    /// <summary>The sizes the screen can be switched to, or none if it keeps the one it has started with.</summary>
    IReadOnlyList<(int Width, int Height)> ScreenSizes { get; }

    /// <summary>Switches to one of <see cref="ScreenSizes"/>. Call it on the UI thread.</summary>
    /// <returns>Whether the screen has this size now.</returns>
    bool SetScreenSize(int width, int height);

    /// <summary>Whether there is a text console to go to.</summary>
    bool HasTextConsole { get; }

    /// <summary>Uses what concerns the whole screen and the devices: the scale, the colours, the mouse and its pointer.</summary>
    void Use(DesktopPreferences preferences);

    void ShowTextConsole();

    /// <summary>Writes what is on the screen as a PNG file. Call it on the UI thread.</summary>
    void SaveScreen(Stream target);

    /// <summary>For the serial port, where the tests listen. Never contains what a user typed.</summary>
    void Log(string message);
}
