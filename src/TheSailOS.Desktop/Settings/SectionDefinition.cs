namespace TheSailOS.Desktop.Settings;

/// <param name="Id">For tests, the log and links from other parts of the desktop.</param>
/// <param name="Icon">Its outline.</param>
/// <param name="Title">Its name.</param>
/// <param name="IsPersonal">Whether it is about the user and not about the computer.</param>
/// <param name="Create">Makes it for a window.</param>
public sealed record SectionDefinition(
    string Id, string Icon, Func<SettingsTextSet, string> Title, bool IsPersonal, Func<SettingsViewModel, SettingsSection> Create);
