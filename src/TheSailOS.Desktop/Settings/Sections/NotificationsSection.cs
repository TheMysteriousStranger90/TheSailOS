namespace TheSailOS.Desktop.Settings.Sections;

public sealed class NotificationsSection : SettingsSection
{
    public NotificationsSection(SettingsViewModel owner)
        : base(owner)
    {
        AddToggle(
            static texts => texts.Settings.Quiet,
            static preferences => preferences.IsQuiet,
            static (preferences, value) => preferences with { IsQuiet = value });
        AddNotificationTime();
        AddNotificationSound();
    }
}
