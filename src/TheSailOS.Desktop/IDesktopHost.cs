namespace TheSailOS.Desktop;

/// <summary>What the desktop needs from the kernel around it.</summary>
public interface IDesktopHost
{
    /// <summary>The size of everything; 1 is 100 %.</summary>
    double Scaling { get; set; }

    /// <summary>Shows everything in the dark or in the light colours.</summary>
    void UseColors(bool isNight);

    /// <summary>Whether there is a text console to go to.</summary>
    bool HasTextConsole { get; }

    void ShowTextConsole();

    /// <summary>For the serial port, where the tests listen. Never contains what a user typed.</summary>
    void Log(string message);
}
