namespace TheSailOS.Desktop.Settings;

/// <summary>
/// The texts of the settings in one language, in the order of the sections. Every property is required, as in
/// <see cref="Localization.TextSet"/>.
/// </summary>
public sealed partial class SettingsTextSet
{
    public required string Title { get; init; }

    public required string Hint { get; init; }

    public required string SearchHint { get; init; }

    public required string Personal { get; init; }

    public required string Computer { get; init; }

    public required string SystemNotice { get; init; }

    public required string Unlocked { get; init; }

    public required string Unlock { get; init; }

    public required string LockAgain { get; init; }

    public required string UnlockAction { get; init; }

    public required string Done { get; init; }

    public required string NotSaved { get; init; }

    public required string Remote { get; init; }

    public required SettingText RemoteDesktop { get; init; }

    public required SettingText RemoteViewOnly { get; init; }

    public required SettingText RemoteWeb { get; init; }

    public required SettingText RemoteFtp { get; init; }

    public required SettingText RemoteTelnet { get; init; }

    public required SettingText RemoteAddresses { get; init; }

    public required SettingText RemoteLocalOnly { get; init; }

    public required SettingText RemoteFtpEncrypted { get; init; }

    public required SettingText RemoteIdle { get; init; }

    public required SettingText RemotePorts { get; init; }

    public required string PortInvalid { get; init; }

    public required SettingText RemoteFingerprint { get; init; }

    public required string RemoteConnections { get; init; }

    public required SettingText RemoteNobody { get; init; }

    public required SettingText RemoteLogins { get; init; }

    public required string RemoteRefused { get; init; }

    public required string Disconnect { get; init; }

    public required string TelnetWarningTitle { get; init; }

    public required string TelnetWarning { get; init; }

    public required string TurnOnAnyway { get; init; }

    public required string FtpWarningTitle { get; init; }

    public required string FtpWarning { get; init; }

    public required string AllowAnyway { get; init; }

    public required string Never { get; init; }

    public required string DaysCount { get; init; }

    public required string Kilobytes { get; init; }

    public required string Mebibytes { get; init; }

    public required string Use { get; init; }

    public required string Save { get; init; }

    public required string Delete { get; init; }

    public required string Create { get; init; }

    public required string Set { get; init; }

    public required string Add { get; init; }

    public required string Remove { get; init; }

    public required string Start { get; init; }

    public required string Stop { get; init; }

    public required string Name { get; init; }

    public required string File { get; init; }

    public required string Display { get; init; }

    public required string Colours { get; init; }

    public required string Wallpaper { get; init; }

    public required string Dock { get; init; }

    public required string LanguageSection { get; init; }

    public required string Keyboard { get; init; }

    public required string Mouse { get; init; }

    public required string Sound { get; init; }

    public required string Notifications { get; init; }

    public required string Accessibility { get; init; }

    public required string Profiles { get; init; }

    public required string Clock { get; init; }

    public required string Network { get; init; }

    public required string Users { get; init; }

    public required string Security { get; init; }

    public required string Disks { get; init; }

    public required string Startup { get; init; }

    public required string TimeMachine { get; init; }

    public required string Tasks { get; init; }

    public required string About { get; init; }

    public required SettingText Scale { get; init; }

    public required SettingText Screen { get; init; }

    public required SettingText ScreenSize { get; init; }

    public required SettingText ScreenAtStart { get; init; }

    public required string ScreenAutomatic { get; init; }

    public required string BootPartition { get; init; }

    public required SettingText Theme { get; init; }

    public required string ContrastTheme { get; init; }

    public required SettingText Accent { get; init; }

    public required SettingText Scene { get; init; }

    public required SettingText Picture { get; init; }

    public required string PictureFailed { get; init; }

    public required string PictureTooLarge { get; init; }

    public required SettingText InDock { get; init; }

    public required SettingText AtLogin { get; init; }

    public required SettingText Language { get; init; }

    public required SettingText DefaultLanguage { get; init; }

    public required SettingText Layout { get; init; }

    public required SettingText DefaultLayout { get; init; }

    public required SettingText TryKeyboard { get; init; }

    public required SettingText MouseSpeed { get; init; }

    public required SettingText LeftHanded { get; init; }

    public required SettingText ScrollReversed { get; init; }

    public required SettingText PointerSize { get; init; }

    public required SettingText Volume { get; init; }

    public required SettingText EffectsVolume { get; init; }

    public required SettingText SoundCardChoice { get; init; }

    public required SettingText TestSound { get; init; }

    public required SettingText NotificationSound { get; init; }

    public required SettingText Quiet { get; init; }

    public required SettingText NotificationTime { get; init; }

    public required SettingText Contrast { get; init; }

    public required SettingText SavedProfiles { get; init; }

    public required SettingText SaveProfile { get; init; }

    public required string ProfileInvalid { get; init; }

    public required SettingText Export { get; init; }

    public required string ExportButton { get; init; }

    public required SettingText Import { get; init; }

    public required string ImportButton { get; init; }

    public required string ImportSystem { get; init; }

    public required string ImportedOwnOnly { get; init; }

    public required string NoSettingsFile { get; init; }

    public required SettingText Reset { get; init; }

    public required string ResetButton { get; init; }

    public required string ResetQuestion { get; init; }

    public required string ResetWarning { get; init; }

    public required SettingText Now { get; init; }

    public required SettingText Uses12Hours { get; init; }

    public required SettingText ShowsSeconds { get; init; }

    public required SettingText ShowsDate { get; init; }

    public required SettingText Zone { get; init; }

    public required SettingText Summer { get; init; }

    public required SettingText AutomaticTime { get; init; }

    public required SettingText AutomaticZone { get; init; }

    public required SettingText LastTimeCheck { get; init; }

    public required SettingText SetClock { get; init; }

    public required string DateAndTime { get; init; }

    public required string TimeInvalid { get; init; }

    public required SettingText NetworkState { get; init; }

    public required SettingText Mask { get; init; }

    public required SettingText NameServer { get; init; }

    public required SettingText HardwareAddress { get; init; }

    public required SettingText NetworkOn { get; init; }

    public required SettingText NetworkCard { get; init; }

    public required SettingText LocalAddress6 { get; init; }

    public required SettingText AutomaticAddress { get; init; }

    public required SettingText FixedAddress { get; init; }

    public required string AddressInvalid { get; init; }

    public required SettingText OwnPassword { get; init; }

    public required string CurrentPassword { get; init; }

    public required SettingText Accounts { get; init; }

    public required string MakeAdministrator { get; init; }

    public required string RevokeAdministrator { get; init; }

    public required string Enable { get; init; }

    public required string Disable { get; init; }

    public required string Disabled { get; init; }

    public required string MustChangePassword { get; init; }

    public required string Group { get; init; }

    public required string DeleteUserQuestion { get; init; }

    public required string DeleteUserWarning { get; init; }

    public required string CannotDeleteYourself { get; init; }

    public required SettingText NewUser { get; init; }

    public required string FirstPassword { get; init; }

    public required SettingText ResetPassword { get; init; }

    public required SettingText JoinGroup { get; init; }

    public required SettingText LeaveGroup { get; init; }

    public required SettingText PasswordLength { get; init; }

    public required SettingText PasswordAge { get; init; }

    public required SettingText LoginFailures { get; init; }

    public required SettingText LoginLock { get; init; }

    public required SettingText DesktopLock { get; init; }

    public required SettingText LogSize { get; init; }

    public required SettingText KeepHistory { get; init; }

    public required SettingText HistoryRoom { get; init; }

    public required SettingText HistoryDays { get; init; }

    public required SettingText HistoryFileSize { get; init; }

    public required SettingText SnapshotInterval { get; init; }

    public required string Hours { get; init; }

    public required SettingText HistoryNow { get; init; }

    public required string HistoryNowText { get; init; }

    public required SettingText HistoryExclude { get; init; }

    public required string Patterns { get; init; }

    public required SettingText OpenTimeMachine { get; init; }

    public required string OpenButton { get; init; }

    public required SettingText ForgetHistory { get; init; }

    public required string ForgetQuestion { get; init; }

    public required string ForgetWarning { get; init; }

    public required SettingText LogFiles { get; init; }

    public required SettingText SystemVolume { get; init; }

    public required string FreeSpace { get; init; }

    public required SettingText DiskList { get; init; }

    public required string Devices { get; init; }

    public required SettingText DevicesMissed { get; init; }

    public required SettingText DevicesWorking { get; init; }

    public required SettingText DevicesBoard { get; init; }

    public required string NoDriver { get; init; }

    public required string EmptyDisk { get; init; }

    public required string RunningSystem { get; init; }

    public required string AnotherSystem { get; init; }

    public required string OtherPartition { get; init; }

    public required SettingText StartDesktop { get; init; }

    public required SettingText Consoles { get; init; }

    public required SettingText ServiceList { get; init; }

    public required string Running { get; init; }

    public required string Stopped { get; init; }

    public required string StartsWithSystem { get; init; }

    public required string StartsByHand { get; init; }

    public required string StartWithSystem { get; init; }

    public required string StartByHand { get; init; }

    public required SettingText TaskList { get; init; }

    public required SettingText NewTask { get; init; }

    public required string When { get; init; }

    public required string Command { get; init; }

    public required string RunNow { get; init; }

    public required string NextRun { get; init; }

    public required string AtNextStart { get; init; }

    public required string ScheduleInvalid { get; init; }

    /// <summary>The names of <see cref="Core.Preferences.AccentColor"/> in its order.</summary>
    public required IReadOnlyList<string> AccentNames { get; init; }

    /// <summary>The names of <see cref="Core.Processes.DeviceKind"/> in its order.</summary>
    public required IReadOnlyList<string> DeviceKinds { get; init; }

    /// <summary>The names of <see cref="Core.Preferences.WallpaperScene"/> in its order, without the own picture.</summary>
    public required IReadOnlyList<string> SceneNames { get; init; }

    /// <summary>What a service does, by its name.</summary>
    public required IReadOnlyDictionary<string, string> ServiceNames { get; init; }
}
