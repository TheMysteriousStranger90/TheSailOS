using System.Collections.Frozen;
using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>Colours as pages write them.</summary>
public static class CssColor
{
    public const uint Transparent = 0;
    public const uint Black = 0xFF000000;
    public const uint White = 0xFFFFFFFF;

    /// <summary>The names that pages really use, out of about 150.</summary>
    private static readonly FrozenDictionary<string, uint> s_names = """
        aliceblue=F0F8FF antiquewhite=FAEBD7 aqua=00FFFF azure=F0FFFF beige=F5F5DC black=000000 blue=0000FF blueviolet=8A2BE2 brown=A52A2A
        chocolate=D2691E coral=FF7F50 cornflowerblue=6495ED crimson=DC143C cyan=00FFFF darkblue=00008B darkcyan=008B8B darkgray=A9A9A9 darkgreen=006400
        darkgrey=A9A9A9 darkorange=FF8C00 darkred=8B0000 darkslategray=2F4F4F deepskyblue=00BFFF dimgray=696969 dodgerblue=1E90FF firebrick=B22222
        forestgreen=228B22 fuchsia=FF00FF gainsboro=DCDCDC ghostwhite=F8F8FF gold=FFD700 goldenrod=DAA520 gray=808080 green=008000 grey=808080
        honeydew=F0FFF0 hotpink=FF69B4 indianred=CD5C5C indigo=4B0082 ivory=FFFFF0 khaki=F0E68C lavender=E6E6FA lightblue=ADD8E6 lightcyan=E0FFFF
        lightgray=D3D3D3 lightgreen=90EE90 lightgrey=D3D3D3 lightyellow=FFFFE0 lime=00FF00 limegreen=32CD32 linen=FAF0E6 magenta=FF00FF maroon=800000
        mediumblue=0000CD midnightblue=191970 mintcream=F5FFFA mistyrose=FFE4E1 navy=000080 oldlace=FDF5E6 olive=808000 orange=FFA500 orangered=FF4500
        orchid=DA70D6 palegreen=98FB98 peachpuff=FFDAB9 pink=FFC0CB plum=DDA0DD powderblue=B0E0E6 purple=800080 rebeccapurple=663399 red=FF0000
        royalblue=4169E1 salmon=FA8072 seagreen=2E8B57 seashell=FFF5EE sienna=A0522D silver=C0C0C0 skyblue=87CEEB slateblue=6A5ACD slategray=708090
        snow=FFFAFA steelblue=4682B4 tan=D2B48C teal=008080 tomato=FF6347 turquoise=40E0D0 violet=EE82EE wheat=F5DEB3 white=FFFFFF whitesmoke=F5F5F5
        yellow=FFFF00 yellowgreen=9ACD32
        """.Split([' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(static entry => entry.Split('=')).ToFrozenDictionary(
            static entry => entry[0], static entry => 0xFF000000 | uint.Parse(entry[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture), StringComparer.OrdinalIgnoreCase);

    /// <returns>The colour as 0xAARRGGBB, or <see langword="null"/>.</returns>
    public static uint? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string value = text.Trim();
        if (value.StartsWith('#'))
        {
            return ParseNumber(value.AsSpan(1));
        }

        if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase))
        {
            return Transparent;
        }

        int open = value.IndexOf('(', StringComparison.Ordinal);
        return open > 0 && value.EndsWith(')') ? ParseFunction(value[..open], value[(open + 1)..^1])
            : s_names.TryGetValue(value, out uint color) ? color
            : null;
    }

    /// <summary>The colour that is seen when one lies over another that is not transparent.</summary>
    public static uint Over(uint color, uint below)
    {
        uint alpha = color >> 24;
        return Black | Mix(16) | Mix(8) | Mix(0);

        uint Mix(int shift) => ((((color >> shift) & 255) * alpha) + (((below >> shift) & 255) * (255 - alpha)) + 127) / 255 << shift;
    }

    /// <summary>How light a colour looks, from 0 to 255.</summary>
    public static int Lightness(uint color) => (int)(((299 * ((color >> 16) & 255)) + (587 * ((color >> 8) & 255)) + (114 * (color & 255))) / 1000);

    private static uint? ParseNumber(ReadOnlySpan<char> digits)
    {
        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint number))
        {
            return null;
        }

        return digits.Length switch
        {
            3 => Black | (((number >> 8) & 15) * 0x110000) | (((number >> 4) & 15) * 0x1100) | ((number & 15) * 0x11),
            4 => ((number & 15) * 0x11000000) | (((number >> 12) & 15) * 0x110000) | (((number >> 8) & 15) * 0x1100) | (((number >> 4) & 15) * 0x11),
            6 => Black | number,
            8 => (number << 24) | (number >> 8),
            _ => null,
        };
    }

    private static uint? ParseFunction(string name, string arguments)
    {
        string[] parts = arguments.Split([',', '/', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is < 3 or > 4)
        {
            return null;
        }

        double alpha = 1;
        if (parts.Length == 4 && !TryParse(parts[3], 1, out alpha))
        {
            return null;
        }

        if (name.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
        {
            return TryParse(parts[0], 255, out double red) && TryParse(parts[1], 255, out double green) && TryParse(parts[2], 255, out double blue)
                ? Pack(alpha, red / 255, green / 255, blue / 255)
                : null;
        }

        return name.StartsWith("hsl", StringComparison.OrdinalIgnoreCase)
            && TryParse(parts[0].Replace("deg", "", StringComparison.OrdinalIgnoreCase), 360, out double hue)
            && TryParse(parts[1], 1, out double saturation)
            && TryParse(parts[2], 1, out double lightness)
            ? FromHue(alpha, hue, saturation, lightness)
            : null;
    }

    private static uint FromHue(double alpha, double hue, double saturation, double lightness)
    {
        double range = saturation * Math.Min(lightness, 1 - lightness);
        return Pack(alpha, Part(0), Part(8), Part(4));

        double Part(int offset)
        {
            double place = (((offset + (hue / 30)) % 12) + 12) % 12;
            return lightness - (range * Math.Max(-1, Math.Min(Math.Min(place - 3, 9 - place), 1)));
        }
    }

    private static uint Pack(double alpha, double red, double green, double blue)
    {
        return (Part(alpha) << 24) | (Part(red) << 16) | (Part(green) << 8) | Part(blue);

        static uint Part(double value) => (uint)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }

    /// <param name="text">A number, or a part of <paramref name="whole"/> in percent.</param>
    /// <param name="whole">What 100 % is.</param>
    /// <param name="value">The number.</param>
    private static bool TryParse(string text, double whole, out double value)
    {
        bool isPercent = text.EndsWith('%');
        if (!double.TryParse(isPercent ? text[..^1] : text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
        {
            return false;
        }

        value = isPercent ? value * whole / 100 : value;
        return true;
    }
}
