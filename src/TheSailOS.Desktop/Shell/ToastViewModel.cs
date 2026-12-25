using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Notifications;

namespace TheSailOS.Desktop.Shell;

/// <summary>A notification that shows itself for a moment.</summary>
public sealed partial class ToastViewModel(Notification notification, long endsAt, Action<ToastViewModel> close, Action open)
{
    public Notification Notification => notification;

    public string Text => notification.Text;

    /// <summary>When it goes away, in the time of <see cref="Environment.TickCount64"/>.</summary>
    public long EndsAt => endsAt;

    [RelayCommand]
    private void Close() => close(this);

    [RelayCommand]
    private void Open() => open();
}
