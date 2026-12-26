using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Logging;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Events;

/// <summary>The event log. It tells who logged in when, so others than administrators need the permission of one.</summary>
public sealed partial class LogViewModel : ObservableObject
{
    private const int MaximumEvents = 2000;

    private readonly DesktopViewModel _desktop;
    private IReadOnlyList<LogEvent> _events = [];

    public LogViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        IsAllowed = desktop.Session.Identity.IsAdministrator;
        if (IsAllowed)
        {
            _ = LoadAsync();
        }
    }

    public Localizer L => _desktop.L;

    [ObservableProperty]
    public partial bool IsAllowed { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<LogRowViewModel> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial string FilterText { get; set; } = "";

    /// <summary>Only warnings and errors.</summary>
    [ObservableProperty]
    public partial bool IsImportantOnly { get; set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public string StatusText => TextSet.Format(L.Current.Apps.EventCount, Rows.Count, _events.Count);

    [RelayCommand]
    public async Task AllowAsync()
    {
        if (await _desktop.Root.ApproveAsync(L.Current.Apps.ReadLog) is not null)
        {
            IsAllowed = true;
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (!IsAllowed)
        {
            return;
        }

        try
        {
            _events = await _desktop.Context.RunAsync("log", () => _desktop.Context.Runtime.System.Log.ReadEvents(MaximumEvents));
            Message = null;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            Message = exception.Message;
        }

        Filter();
    }

    partial void OnFilterTextChanged(string value) => Filter();

    partial void OnIsImportantOnlyChanged(bool value) => Filter();

    private void Filter()
    {
        string wanted = FilterText.Trim();
        Rows =
        [
            .. _events
                .Where(item => !IsImportantOnly || item.Level != EventLevel.Info)
                .Where(item => wanted.Length == 0
                    || item.Message.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                    || item.User.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                    || item.Time.StartsWith(wanted, StringComparison.Ordinal))
                .Select(item => new LogRowViewModel(item, L.Current.Apps.LevelNames[(int)item.Level])),
        ];
        OnPropertyChanged(nameof(StatusText));
    }
}
