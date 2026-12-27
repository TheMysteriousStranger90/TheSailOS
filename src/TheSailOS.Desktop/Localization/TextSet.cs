using System.Globalization;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Settings;

namespace TheSailOS.Desktop.Localization;

/// <summary>
/// All texts of the desktop in one language. Every property is required, so a language with a missing text does
/// not compile. <c>{0}</c> stands for a value; <see cref="Format"/> fills it in.
/// </summary>
public sealed partial class TextSet
{
    /// <summary>The language code for the tab in the corner and the login.</summary>
    public required string Code { get; init; }

    /// <summary>The name of the language in itself.</summary>
    public required string Name { get; init; }

    /// <summary>From Sunday, as <see cref="DayOfWeek"/> counts.</summary>
    public required IReadOnlyList<string> Days { get; init; }

    public required IReadOnlyList<string> Months { get; init; }

    /// <summary>{0} is the day of the week, {1} the day, {2} the month.</summary>
    public required string DateFormat { get; init; }

    public required string Welcome { get; init; }

    public required string UserName { get; init; }

    public required string Password { get; init; }

    public required string NewPassword { get; init; }

    public required string RepeatPassword { get; init; }

    public required string SignIn { get; init; }

    public required string Checking { get; init; }

    public required string WrongLogin { get; init; }

    public required string WrongPassword { get; init; }

    public required string LockedFor { get; init; }

    public required string Seconds { get; init; }

    public required string Minutes { get; init; }

    public required string ChangePasswordTitle { get; init; }

    public required string ChangePasswordHint { get; init; }

    public required string ChangePassword { get; init; }

    public required string FirstUserTitle { get; init; }

    public required string FirstUserHint { get; init; }

    public required string CreateUser { get; init; }

    public required string LiveHint { get; init; }

    public required string StartLive { get; init; }

    public required string NameLength { get; init; }

    public required string NameCharacters { get; init; }

    public required string NameReserved { get; init; }

    public required string PasswordTooShort { get; init; }

    public required string PasswordTooLong { get; init; }

    public required string PasswordIsName { get; init; }

    public required string PasswordTooEasy { get; init; }

    public required string PasswordUnchanged { get; init; }

    public required string PasswordsDiffer { get; init; }

    public required string Locked { get; init; }

    public required string Unlock { get; init; }

    public required string Network { get; init; }

    public required string Sound { get; init; }

    public required string Language { get; init; }

    public required string Appearance { get; init; }

    public required string Notifications { get; init; }

    public required string Session { get; init; }

    public required string AllApps { get; init; }

    public required string SearchHint { get; init; }

    public required string NothingFound { get; init; }

    public required string Lock { get; init; }

    public required string LogOut { get; init; }

    public required string Restart { get; init; }

    public required string ShutDown { get; init; }

    public required string TextConsole { get; init; }

    public required string TextConsoleHint { get; init; }

    public required string Action { get; init; }

    public required string Minimize { get; init; }

    public required string Maximize { get; init; }

    public required string Restore { get; init; }

    public required string Close { get; init; }

    public required string MoveToDesktop { get; init; }

    public required string Desktop { get; init; }

    public required string DesktopEmpty { get; init; }

    public required string Pin { get; init; }

    public required string Unpin { get; init; }

    public required string CloseWindows { get; init; }

    public required string NetworkConnected { get; init; }

    public required string NetworkConnecting { get; init; }

    public required string NetworkOff { get; init; }

    public required string NetworkNoCard { get; init; }

    public required string NetworkNoCable { get; init; }

    public required string Address { get; init; }

    public required string Gateway { get; init; }

    public required string TurnOn { get; init; }

    public required string TurnOff { get; init; }

    public required string TurnNetworkOn { get; init; }

    public required string TurnNetworkOff { get; init; }

    public required string TestTone { get; init; }

    public required string NoSoundCard { get; init; }

    public required string DesktopLanguage { get; init; }

    public required string KeyboardLayout { get; init; }

    public required string KeyboardHint { get; init; }

    public required string Night { get; init; }

    public required string Day { get; init; }

    public required string Colours { get; init; }

    public required string Scale { get; init; }

    public required string Quiet { get; init; }

    public required string NoNotifications { get; init; }

    public required string ClearAll { get; init; }

    public required string LiveNotice { get; init; }

    public required string DefaultPasswordNotice { get; init; }

    public required string PreferencesNotSaved { get; init; }

    public required string AppFailed { get; init; }

    public required string ApprovalTitle { get; init; }

    public required string ApprovalText { get; init; }

    public required string ApprovalOwn { get; init; }

    public required string AdministratorName { get; init; }

    public required string NotAllowed { get; init; }

    public required string Allow { get; init; }

    public required string Cancel { get; init; }

    /// <summary>The title of the window for choosing a file.</summary>
    public required string ChooseFile { get; init; }

    /// <summary>The button that takes the chosen file or opens the chosen folder.</summary>
    public required string Choose { get; init; }

    /// <summary>The button beside a field for a path.</summary>
    public required string Browse { get; init; }

    public required string NothingToChoose { get; init; }

    public required string RestartQuestion { get; init; }

    public required string ShutDownQuestion { get; init; }

    public required string LogOutQuestion { get; init; }

    public required string WindowsWillClose { get; init; }

    public required string TurningOff { get; init; }

    public required string About { get; init; }

    public required string AboutHint { get; init; }

    public required string Version { get; init; }

    public required string User { get; init; }

    public required string Administrator { get; init; }

    public required string Storage { get; init; }

    public required string StorageDisk { get; init; }

    public required string StorageMemory { get; init; }

    public required string Processors { get; init; }

    public required string Uptime { get; init; }

    public required string Developer { get; init; }

    public required string DeveloperName { get; init; }

    public required string Website { get; init; }

    public required string DevelopedIn { get; init; }

    public required string FullScreen { get; init; }

    public required string FullScreenHint { get; init; }

    public required string SetupHint { get; init; }

    public required string SetupEmpty { get; init; }

    public required string SetupPartitions { get; init; }

    public required string SetupAnotherSystem { get; init; }

    public required string SetupWarning { get; init; }

    public required string SetupType { get; init; }

    public required string SetupErase { get; init; }

    public required string SetupWorking { get; init; }

    public required string SetupGoOn { get; init; }

    public required string SetupGoOnHint { get; init; }

    public required string SetupDoneTitle { get; init; }

    public required string SetupDone { get; init; }

    public required string SetupDoneBoots { get; init; }

    public required string LicensesTitle { get; init; }

    public required string LicensesBack { get; init; }

    public required string Shortcuts { get; init; }

    public required string ShortcutsHint { get; init; }

    public required string ShortcutMenu { get; init; }

    public required string ShortcutSwitch { get; init; }

    public required string ShortcutSnap { get; init; }

    public required string ShortcutUp { get; init; }

    public required string ShortcutDown { get; init; }

    public required string ShortcutClose { get; init; }

    public required string ShortcutDesktops { get; init; }

    public required string ShortcutNotifications { get; init; }

    public required string ShortcutLock { get; init; }

    public required string ShortcutLayout { get; init; }

    public required string ShortcutConsoles { get; init; }

    public required string Gallery { get; init; }

    public required string GalleryHint { get; init; }

    public required string AllSettings { get; init; }

    public required SettingsTextSet Settings { get; init; }

    public required AppTextSet Apps { get; init; }

    public static TextSet For(InterfaceLanguage language) => language switch
    {
        InterfaceLanguage.Russian => Russian,
        InterfaceLanguage.Italian => Italian,
        _ => English,
    };

    public static string Format(string text, params object[] values) => string.Format(CultureInfo.InvariantCulture, text, values);

    /// <summary>The kernel has no culture data, so dates are put together here.</summary>
    public string FormatDate(DateTimeOffset date) => Format(DateFormat, Days[(int)date.DayOfWeek], date.Day, Months[date.Month - 1]);

    /// <summary>A waiting time, rounded up.</summary>
    public string FormatDelay(TimeSpan time) =>
        time.TotalMinutes < 1 ? Format(Seconds, (int)Math.Ceiling(time.TotalSeconds)) : Format(Minutes, (int)Math.Ceiling(time.TotalMinutes));

    public string Describe(AccountProblem problem, int minimumPasswordLength) => problem switch
    {
        AccountProblem.NameLength => NameLength,
        AccountProblem.NameCharacters => NameCharacters,
        AccountProblem.NameReserved => NameReserved,
        AccountProblem.PasswordTooShort => Format(PasswordTooShort, minimumPasswordLength),
        AccountProblem.PasswordTooLong => PasswordTooLong,
        AccountProblem.PasswordIsName => PasswordIsName,
        AccountProblem.PasswordTooEasy => PasswordTooEasy,
        AccountProblem.PasswordUnchanged => PasswordUnchanged,
        _ => PasswordsDiffer,
    };
}
