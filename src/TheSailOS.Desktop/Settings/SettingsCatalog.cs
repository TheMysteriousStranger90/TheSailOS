using TheSailOS.Desktop.Settings.Sections;

namespace TheSailOS.Desktop.Settings;

/// <summary>The sections of the settings. This is the only place where they are registered.</summary>
public static class SettingsCatalog
{
    public static IReadOnlyList<SectionDefinition> All { get; } =
    [
        new("display", "Screen", static texts => texts.Display, IsPersonal: true, static owner => new DisplaySection(owner)),
        new("appearance", "Moon", static texts => texts.Colours, IsPersonal: true, static owner => new AppearanceSection(owner)),
        new("wallpaper", "Picture", static texts => texts.Wallpaper, IsPersonal: true, static owner => new WallpaperSection(owner)),
        new("dock", "Dock", static texts => texts.Dock, IsPersonal: true, static owner => new DockSection(owner)),
        new("language", "Globe", static texts => texts.LanguageSection, IsPersonal: true, static owner => new LanguageSection(owner)),
        new("keyboard", "Keyboard", static texts => texts.Keyboard, IsPersonal: true, static owner => new KeyboardSection(owner)),
        new("mouse", "Mouse", static texts => texts.Mouse, IsPersonal: true, static owner => new MouseSection(owner)),
        new("sound", "Sound", static texts => texts.Sound, IsPersonal: true, static owner => new SoundSection(owner)),
        new("notifications", "Bell", static texts => texts.Notifications, IsPersonal: true, static owner => new NotificationsSection(owner)),
        new("accessibility", "Person", static texts => texts.Accessibility, IsPersonal: true, static owner => new AccessibilitySection(owner)),
        new("profiles", "Folder", static texts => texts.Profiles, IsPersonal: true, static owner => new ProfilesSection(owner)),
        new("timemachine", "History", static texts => texts.TimeMachine, IsPersonal: false, static owner => new TimeMachineSection(owner)),
        new("clock", "Clock", static texts => texts.Clock, IsPersonal: false, static owner => new ClockSection(owner)),
        new("network", "Network", static texts => texts.Network, IsPersonal: false, static owner => new NetworkSection(owner)),
        new("remote", "Remote", static texts => texts.Remote, IsPersonal: false, static owner => new RemoteSection(owner)),
        new("users", "User", static texts => texts.Users, IsPersonal: false, static owner => new UsersSection(owner)),
        new("security", "Shield", static texts => texts.Security, IsPersonal: false, static owner => new SecuritySection(owner)),
        new("disks", "Disk", static texts => texts.Disks, IsPersonal: false, static owner => new DisksSection(owner)),
        new("devices", "Chip", static texts => texts.Devices, IsPersonal: false, static owner => new DevicesSection(owner)),
        new("services", "Gears", static texts => texts.Startup, IsPersonal: false, static owner => new ServicesSection(owner)),
        new("tasks", "Calendar", static texts => texts.Tasks, IsPersonal: false, static owner => new TasksSection(owner)),
        new("system", "Info", static texts => texts.About, IsPersonal: false, static owner => new SystemSection(owner)),
    ];
}
