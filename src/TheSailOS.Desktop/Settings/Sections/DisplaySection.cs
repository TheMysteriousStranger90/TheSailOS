using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class DisplaySection : SettingsSection
{
    public DisplaySection(SettingsViewModel owner)
        : base(owner)
    {
        AddScale();
        Add(new InfoRow(static texts => texts.Settings.Screen, () => $"{Context.Host.ScreenSize.Width} × {Context.Host.ScreenSize.Height}"));
    }
}
