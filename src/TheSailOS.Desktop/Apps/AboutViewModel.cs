using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core;
using TheSailOS.Core.Scheduling;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps;

public sealed class AboutViewModel(DesktopContext context, string userName) : ObservableObject, IRefreshable
{
    public Localizer L => context.Localizer;

    public string Version { get; } = ProductInfo.Version;

    public string User => userName;

    public bool IsAdministrator => context.Runtime.System.Users.Find(userName)?.Identity.IsAdministrator == true;

    public bool IsLive => context.Runtime.System.IsLive;

    public string Processors => context.Runtime.Processes.Probe.ProcessorCount.ToString(CultureInfo.InvariantCulture);

    public string Uptime => TimeText.Format(TimeSpan.FromSeconds(Math.Floor(context.Runtime.Processes.Probe.Uptime.TotalSeconds)));

    public void Refresh() => OnPropertyChanged(nameof(Uptime));
}
