using Cosmos.Kernel.System.Diagnostics;

namespace TheSailOS.Kernel;

/// <summary>Debug log on the serial port (COM1), visible in the terminal that ran <c>cosmos run</c>.</summary>
internal static class SerialLog
{
    public static void WriteLine(string message) => Log.WriteString($"[TheSailOS] {message}\n");
}
