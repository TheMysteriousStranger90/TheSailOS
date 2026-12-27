namespace TheSailOS.Core.Preferences;

/// <summary>Which sizes of the screen are offered.</summary>
public static class ScreenSizing
{
    /// <summary>What the system itself needs beside the pictures of the screen.</summary>
    private const long Reserve = 32L * 1024 * 1024;

    /// <summary>The screen exists several times: as the last frame, on the canvas, for fading and for the browser.</summary>
    private const int Copies = 5;

    private static readonly (int Width, int Height)[] s_usual =
    [
        (1024, 768), (1152, 864), (1280, 720), (1280, 800), (1280, 960), (1280, 1024), (1366, 768), (1440, 900), (1600, 900), (1600, 1200), (1680, 1050),
        (1920, 1080), (1920, 1200), (2560, 1440), (2560, 1600), (3840, 2160),
    ];

    /// <summary>Drivers list dozens of sizes. The desktop needs at least 1024 × 720, and nobody looks for the odd ones.</summary>
    public static bool IsUsual(int width, int height) => s_usual.Contains((width, height));

    /// <summary>Whether there is enough memory for the pictures of a screen.</summary>
    public static bool Fits(int width, int height, long freeMemory) => ((long)width * height * sizeof(int) * Copies) + Reserve <= freeMemory;
}
