using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>What is in the dock, and what opens after the login.</summary>
public sealed class DockSection : SettingsSection
{
    public DockSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new HeadingRow(static texts => texts.Settings.InDock));
        foreach (AppDefinition app in owner.Desktop.Apps)
        {
            Add(new ToggleRow(
                texts => new SettingText(app.Title(texts)),
                () => Desktop.PinnedApps.Contains(app.Id),
                _ =>
                {
                    Desktop.TogglePinned(app);
                    return Task.CompletedTask;
                }));
        }

        Add(new HeadingRow(static texts => texts.Settings.AtLogin));
        foreach (AppDefinition app in owner.Desktop.Apps)
        {
            Add(new ToggleRow(
                texts => new SettingText(app.Title(texts)),
                () => Preferences.StartApps.Contains(app.Id),
                value => Change(Preferences with
                {
                    StartApps = value ? [.. Preferences.StartApps, app.Id] : [.. Preferences.StartApps.Where(id => id != app.Id)],
                })));
        }
    }
}
