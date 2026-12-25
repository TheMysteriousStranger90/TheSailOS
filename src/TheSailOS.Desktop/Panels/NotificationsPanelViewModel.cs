using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Notifications;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

public sealed partial class NotificationsPanelViewModel : PanelViewModel
{
    private readonly DesktopViewModel _desktop;

    public NotificationsPanelViewModel(DesktopContext context, DesktopViewModel desktop)
        : base(context)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        Center.Changed += OnChanged;
        Center.MarkRead();
    }

    public override string Id => "notifications";

    public IReadOnlyList<NotificationItem> Items =>
    [
        .. Center.Items.Select(item => new NotificationItem(
            Center, item, item.Time.ToString("HH:mm", CultureInfo.InvariantCulture))),
    ];

    public bool IsEmpty => Center.Items.Count == 0;

    public bool IsQuiet
    {
        get => _desktop.Preferences.IsQuiet;
        set => _desktop.Change(_desktop.Preferences with { IsQuiet = value });
    }

    private NotificationCenter Center => _desktop.Notifications;

    public override void OnClosed() => Center.Changed -= OnChanged;

    [RelayCommand]
    private void ClearAll() => Center.Clear();

    private void OnChanged(object? sender, EventArgs args)
    {
        // What comes while the list is open is seen at once.
        Center.MarkRead();
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
