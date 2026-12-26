using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class SecuritySection : SettingsSection
{
    public SecuritySection(SettingsViewModel owner)
        : base(owner)
    {
        AddNumber(static texts => texts.Settings.PasswordLength, "password.min-length", [8, 10, 12, 14, 16, 20, 24, 32], FormatNumber);
        AddNumber(static texts => texts.Settings.PasswordAge, "password.max-age-days", [0, 30, 60, 90, 180, 365], FormatDays);
        AddNumber(static texts => texts.Settings.LoginFailures, "login.max-failures", [3, 4, 5, 6, 8, 10], FormatNumber);
        AddNumber(static texts => texts.Settings.LoginLock, "login.lock-minutes", [1, 2, 5, 10, 15, 30, 60], FormatMinutes);
        AddNumber(static texts => texts.Settings.DesktopLock, "desktop.lock-minutes", [0, 1, 2, 5, 10, 15, 30, 60, 120, 240], FormatMinutes);
        AddNumber(static texts => texts.Settings.LogSize, "log.max-kilobytes", [64, 128, 256, 512, 1024], size => TextSet.Format(Texts.Kilobytes, size));
        AddNumber(static texts => texts.Settings.LogFiles, "log.files", [1, 2, 3, 4, 6, 8, 12], FormatNumber);
    }

    private static string FormatNumber(int number) => TextSet.Format("{0}", number);

    private string FormatDays(int days) => days == 0 ? Texts.Never : TextSet.Format(Texts.DaysCount, days);
}
