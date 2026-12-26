using Avalonia.Media;
using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop.Theme;

/// <summary>
/// The colours that differ from <c>Colors.axaml</c>, which has those of the project for night and day: the accents and
/// the whole contrast theme.
/// </summary>
public sealed record ThemePalette(bool IsDark, IReadOnlyDictionary<string, Color> Colors)
{
    private const string Prefix = "Sail.";

    private static readonly ThemePalette s_contrast = new(
        IsDark: true,
        Create(
            ("Accent", "#FFE14D"), ("AccentHover", "#FFF1A8"), ("OnAccent", "#000000"), ("Highlight", "#FFE14D"), ("Selection", "#3D3500"),
            ("Surface", "#000000"), ("Panel", "#000000"), ("Raised", "#262626"), ("Hover", "#4A4A4A"), ("Text", "#FFFFFF"), ("Muted", "#E0E0E0"),
            ("Danger", "#FFA3B1"), ("Dim", "#D0000000"), ("SkyStart", "#000000"), ("SkyEnd", "#000000"), ("Canvas", "#8A8A8A"), ("Water", "#262626")));

    /// <summary>What Avalonia's own controls use as their accent.</summary>
    public Color ControlAccent { get; init; }

    public static ThemePalette Get(DesktopTheme theme, AccentColor accent)
    {
        if (theme == DesktopTheme.Contrast)
        {
            // The knob of a switch is white, so the yellow of the theme does not work there.
            return s_contrast with { ControlAccent = Color.Parse("#A07800") };
        }

        bool isNight = theme == DesktopTheme.Night;
        (string fill, string hover, string highlight, string selection)? colors = (accent, isNight) switch
        {
            (AccentColor.Purple, false) => ("#68217A", "#4E165C", "#68217A", "#F0E1F5"),
            (AccentColor.Blue, true) => ("#1363D2", "#0D47A1", "#8AB8FF", "#182C4A"),
            (AccentColor.Teal, true) => ("#0F766E", "#115E59", "#5EEAD4", "#14332F"),
            (AccentColor.Teal, false) => ("#0F766E", "#115E59", "#115E59", "#D3F0EC"),
            (AccentColor.Green, true) => ("#2E7D32", "#1B5E20", "#86D98B", "#1B331D"),
            (AccentColor.Green, false) => ("#2E7D32", "#1B5E20", "#1B5E20", "#DDF1DE"),
            (AccentColor.Orange, true) => ("#B45309", "#92400E", "#FDBA74", "#3B2611"),
            (AccentColor.Orange, false) => ("#B45309", "#92400E", "#92400E", "#FBE8D3"),
            (AccentColor.Red, true) => ("#B91C1C", "#991B1B", "#FCA5A5", "#3F1A1C"),
            (AccentColor.Red, false) => ("#B91C1C", "#991B1B", "#991B1B", "#FBE0E0"),
            (AccentColor.Graphite, true) => ("#4B5563", "#374151", "#D1D5DB", "#34343A"),
            (AccentColor.Graphite, false) => ("#4B5563", "#374151", "#374151", "#E3E7EC"),
            _ => null,
        };
        if (colors is not var (own, over, mark, background))
        {
            return new ThemePalette(isNight, Create()) { ControlAccent = Color.Parse(isNight ? "#8E3BA3" : "#1363D2") };
        }

        return new ThemePalette(
            isNight, Create(("Accent", own), ("AccentHover", over), ("Highlight", mark), ("Selection", background), ("Canvas", own)))
        {
            ControlAccent = Color.Parse(own),
        };
    }

    /// <summary>The colour that stands for an accent in the settings.</summary>
    public static Color GetSample(AccentColor accent, bool isNight) => accent switch
    {
        AccentColor.Sail => Color.Parse(isNight ? "#68217A" : "#1363D2"),
        AccentColor.Purple => Color.Parse("#68217A"),
        AccentColor.Blue => Color.Parse("#1363D2"),
        _ => Get(DesktopTheme.Night, accent).ControlAccent,
    };

    private static Dictionary<string, Color> Create(params ReadOnlySpan<(string Name, string Color)> colors)
    {
        var result = new Dictionary<string, Color>();
        foreach ((string name, string color) in colors)
        {
            result.Add(Prefix + name, Color.Parse(color));
        }

        return result;
    }
}
