using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class MouseSection : SettingsSection
{
    private static readonly int[] s_speeds = [100, 125, 150, 175, 200, 250, 300];

    public MouseSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new StepperRow(
            static texts => texts.Settings.MouseSpeed,
            s_speeds,
            () => Preferences.MouseSpeed,
            speed => Change(Preferences with { MouseSpeed = speed }),
            static speed => $"{speed} %"));
        AddToggle(
            static texts => texts.Settings.LeftHanded,
            static preferences => preferences.IsLeftHanded,
            static (preferences, value) => preferences with { IsLeftHanded = value });
        AddToggle(
            static texts => texts.Settings.ScrollReversed,
            static preferences => preferences.IsScrollReversed,
            static (preferences, value) => preferences with { IsScrollReversed = value });
        AddPointerSize();
    }
}
