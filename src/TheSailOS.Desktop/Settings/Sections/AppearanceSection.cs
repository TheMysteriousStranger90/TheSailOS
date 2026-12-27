using Avalonia.Media.Immutable;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Settings.Rows;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class AppearanceSection : SettingsSection
{
    public AppearanceSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new ChoiceRow(
            static texts => texts.Settings.Theme,
            [
                CreateTheme(DesktopTheme.Night, () => Context.Texts.Night),
                CreateTheme(DesktopTheme.Day, () => Context.Texts.Day),
                CreateTheme(DesktopTheme.Contrast, () => Texts.ContrastTheme),
            ]));
        Add(new ChoiceRow(
            static texts => texts.Settings.Accent,
            [
                .. Enum.GetValues<AccentColor>().Select(accent => new OptionViewModel(
                    $"accent-{accent}",
                    () => Texts.AccentNames[(int)accent],
                    () => Preferences.Accent == accent,
                    () => Change(Preferences with { Accent = accent }))
                {
                    GetSample = () => new ImmutableSolidColorBrush(ThemePalette.GetSample(accent, isNight: Preferences.Theme != DesktopTheme.Day)),
                }),
            ]));
    }

    private OptionViewModel CreateTheme(DesktopTheme theme, Func<string> text) =>
        new($"theme-{theme}", text, () => Preferences.Theme == theme, () => Change(Preferences with { Theme = theme }));
}
