using Avalonia.Media;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop.Tests.Theme;

public sealed class ThemePaletteTests
{
    /// <summary>What normal text needs to be readable, according to WCAG 2.</summary>
    private const double Readable = 4.5;

    public static TheoryData<DesktopTheme, AccentColor> All
    {
        get
        {
            var data = new TheoryData<DesktopTheme, AccentColor>();
            foreach (DesktopTheme theme in Enum.GetValues<DesktopTheme>())
            {
                foreach (AccentColor accent in Enum.GetValues<AccentColor>())
                {
                    data.Add(theme, accent);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Get_EveryAccent_LeavesTextReadable(DesktopTheme theme, AccentColor accent)
    {
        ThemePalette palette = ThemePalette.Get(theme, accent);
        if (palette.Colors.Count == 0)
        {
            return;
        }

        Color surface = palette.Colors.GetValueOrDefault("Sail.Surface", Color.Parse(palette.IsDark ? "#1A1A1E" : "#FFFFFF"));
        Color onAccent = palette.Colors.GetValueOrDefault("Sail.OnAccent", Colors.White);

        Assert.True(Contrast(palette.Colors["Sail.Accent"], onAccent) >= Readable, "Text on buttons");
        Assert.True(Contrast(palette.Colors["Sail.AccentHover"], onAccent) >= Readable, "Text on buttons under the pointer");
        Assert.True(Contrast(palette.Colors["Sail.Highlight"], surface) >= Readable, "Marked text");
        Assert.True(Contrast(palette.Colors["Sail.Highlight"], palette.Colors["Sail.Selection"]) >= Readable, "The chosen line");
    }

    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
    {
        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        static double Linear(byte value)
        {
            double part = value / 255.0;
            return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
        }
    }
}
