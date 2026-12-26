using System.Globalization;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>Sizes for people.</summary>
public static class ByteText
{
    private static readonly string[] s_units = ["KiB", "MiB", "GiB", "TiB"];

    public static string Format(double bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes:0} B");
        }

        int unit = -1;
        while (bytes >= 1024 && unit < s_units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes:0.#} {s_units[unit]}");
    }
}
