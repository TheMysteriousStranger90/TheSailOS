using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop;

public sealed class App : Application
{
    /// <summary>The wallpaper draws with colours, everything else with brushes.</summary>
    private static readonly string[] s_plainColors = ["Sail.SkyStart", "Sail.SkyEnd", "Sail.Canvas", "Sail.Water"];

    private (DesktopTheme Theme, AccentColor Accent) _colors;
    private ResourceDictionary? _overrides;

    /// <summary>Changes the colours of everything on the screen. Call it on the UI thread.</summary>
    public static void UseColors(DesktopTheme theme, AccentColor accent) => ((App)Current!).Use(theme, accent);

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    private void Use(DesktopTheme theme, AccentColor accent)
    {
        if (_colors == (theme, accent))
        {
            return;
        }

        _colors = (theme, accent);
        ThemePalette palette = ThemePalette.Get(theme, accent);
        ThemeVariant variant = palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        Styles.OfType<FluentTheme>().Single().Palettes[variant].Accent = palette.ControlAccent;

        // One dictionary at once: every change makes all controls look for their colours again.
        IList<IResourceProvider> dictionaries = Resources.MergedDictionaries;
        if (_overrides is not null)
        {
            dictionaries.Remove(_overrides);
            _overrides = null;
        }

        if (palette.Colors.Count > 0)
        {
            _overrides = [];
            foreach ((string name, Color color) in palette.Colors)
            {
                _overrides.Add(name, s_plainColors.Contains(name) ? color : new ImmutableSolidColorBrush(color));
            }

            dictionaries.Add(_overrides);
        }

        RequestedThemeVariant = variant;
    }
}
