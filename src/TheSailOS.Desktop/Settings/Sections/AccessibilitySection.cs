using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>What helps to see, to point and to notice, collected from the other sections.</summary>
public sealed class AccessibilitySection : SettingsSection
{
    public AccessibilitySection(SettingsViewModel owner)
        : base(owner)
    {
        AddToggle(
            static texts => texts.Settings.Contrast,
            static preferences => preferences.Theme == DesktopTheme.Contrast,
            static (preferences, value) => preferences with { Theme = value ? DesktopTheme.Contrast : DesktopTheme.Night });
        AddScale();
        AddPointerSize();
        AddNotificationTime();
        AddNotificationSound();
    }
}
