using TheSailOS.Core;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class SystemSection : SettingsSection
{
    public SystemSection(SettingsViewModel owner)
        : base(owner)
    {
        var about = new AboutViewModel(Context, Desktop.Session.UserName);
        Add(new InfoRow(static texts => new SettingText(texts.Version), static () => $"{ProductInfo.Name} {ProductInfo.Version}"));
        Add(new InfoRow(static texts => new SettingText(texts.User), () => about.User));
        Add(new InfoRow(static texts => new SettingText(texts.Storage), () => about.IsLive ? Context.Texts.StorageMemory : Context.Texts.StorageDisk));
        Add(new InfoRow(static texts => new SettingText(texts.Processors), () => about.Processors));
        Add(new InfoRow(static texts => new SettingText(texts.Uptime), () => about.Uptime));
        Add(new InfoRow(static texts => new SettingText(texts.Developer), () => about.Developer));
        Add(new InfoRow(static texts => new SettingText(texts.Website), () => about.Site));
        Add(new InfoRow(static _ => new SettingText("GitHub"), () => about.Code));
        Add(new InfoRow(static _ => new SettingText("Email"), () => about.Mail));
        Add(new InfoRow(static texts => new SettingText(texts.DevelopedIn), () => about.Years));
    }
}
