using TheSailOS.Core.Logging;
using TheSailOS.Core.Services;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>What starts with the computer.</summary>
public sealed class ServicesSection : SettingsSection
{
    public ServicesSection(SettingsViewModel owner)
        : base(owner)
    {
        AddSwitch(static texts => texts.Settings.StartDesktop, "desktop.start");
        AddNumber(static texts => texts.Settings.Consoles, "console.count", [1, 2, 3, 4, 5, 6], static count => Localization.TextSet.Format("{0}", count));
        Add(new HeadingRow(static texts => texts.Settings.ServiceList));
        foreach (SystemService service in Runtime.Services.Services)
        {
            string name = service.Name;
            Add(new ButtonRow(
                texts => new SettingText(texts.Settings.ServiceNames.GetValueOrDefault(name, service.Description), Describe(name, texts.Settings)),
                new RowButton("switch-" + name, () => Runtime.Services.IsRunning(name) ? Texts.Stop : Texts.Start, () => SwitchAsync(name)),
                new RowButton("enable-" + name, () => Runtime.Services.IsEnabled(name) ? Texts.StartByHand : Texts.StartWithSystem, () => ToggleEnabledAsync(name)))
            {
                IsSystem = true,
            });
        }
    }

    private string Describe(string name, SettingsTextSet texts) => string.Join(
        ", ",
        name,
        Runtime.Services.IsRunning(name) ? texts.Running : texts.Stopped,
        Runtime.Services.IsEnabled(name) ? texts.StartsWithSystem : texts.StartsByHand);

    private Task<bool> ToggleEnabledAsync(string name) => Owner.RunSystemAsync(administrator =>
    {
        bool isEnabled = !Runtime.Services.IsEnabled(name);
        Runtime.Services.SetEnabled(name, isEnabled);
        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Service {name} {(isEnabled ? "starts" : "does not start")} with the system");
    });

    private Task<bool> SwitchAsync(string name) => Owner.RunSystemAsync(administrator =>
    {
        bool wasRunning = Runtime.Services.IsRunning(name);
        if (wasRunning)
        {
            Runtime.Services.Stop(name);
        }
        else
        {
            Runtime.Services.Start(name);
        }

        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Service {name} {(wasRunning ? "stopped" : "started")}");
    });
}
