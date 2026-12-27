using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core;
using TheSailOS.Core.Scheduling;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps;

/// <param name="context">The services.</param>
/// <param name="userName">Who is logged in.</param>
/// <param name="open">Opens a page in the browser.</param>
public sealed partial class AboutViewModel(DesktopContext context, string userName, Action<Uri>? open = null) : ObservableObject, IRefreshable
{
    public Localizer L => context.Localizer;

    public string Version { get; } = ProductInfo.Version;

    public string Developer { get; } = ProductInfo.Developer;

    public string Site { get; } = ProductInfo.DeveloperSite;

    public string Code { get; } = ProductInfo.DeveloperCode;

    public string Mail { get; } = ProductInfo.DeveloperMail;

    public string Years { get; } = ProductInfo.Years;

    /// <summary>The licenses instead of everything else.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Lines))]
    public partial bool ShowsLicenses { get; private set; }

    /// <summary>The text of the licenses, only while it is shown.</summary>
    public IReadOnlyList<string> Lines => ShowsLicenses ? Licenses.ReadLines() : [];

    public string User => userName;

    public bool IsAdministrator => context.Runtime.System.Users.Find(userName)?.Identity.IsAdministrator == true;

    public bool IsLive => context.Runtime.System.IsLive;

    public string Processors => context.Runtime.Processes.Probe.ProcessorCount.ToString(CultureInfo.InvariantCulture);

    public string Uptime => TimeText.Format(TimeSpan.FromSeconds(Math.Floor(context.Runtime.Processes.Probe.Uptime.TotalSeconds)));

    [RelayCommand]
    private void ToggleLicenses() => ShowsLicenses = !ShowsLicenses;

    [RelayCommand]
    private void Open(string address) => open?.Invoke(new Uri(address));

    public void Refresh() => OnPropertyChanged(nameof(Uptime));
}
