using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Notifications;

namespace TheSailOS.Desktop.Panels;

public sealed partial class NotificationItem(NotificationCenter center, Notification notification, string time)
{
    public string Text => notification.Text;

    public string Time => time;

    [RelayCommand]
    private void Remove() => center.Remove(notification);
}
