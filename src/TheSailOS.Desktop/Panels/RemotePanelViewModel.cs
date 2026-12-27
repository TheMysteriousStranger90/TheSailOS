using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Settings.Sections;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

/// <summary>Who is logged in from other machines, with a button to end it at once.</summary>
public sealed partial class RemotePanelViewModel : PanelViewModel
{
    private readonly DesktopViewModel _desktop;

    public RemotePanelViewModel(DesktopContext context, DesktopViewModel desktop)
        : base(context)
    {
        _desktop = desktop;
        Refresh();
    }

    public override string Id => "remote";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<RemoteItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    public override void Refresh()
    {
        RemoteItem[] items =
        [
            .. RemoteSection.GetConnections(_desktop).Select(connection => new RemoteItem(
                connection.Id, $"{connection.UserName}, {connection.Protocol}", connection.Address, new AsyncRelayCommand(() => DisconnectAsync(connection.Id)))),
        ];

        // Only when something has changed, or a button would be replaced while it is pressed.
        if (!items.Select(static item => item.Id).SequenceEqual(Items.Select(static item => item.Id)))
        {
            Items = items;
        }
    }

    [RelayCommand]
    private void ShowSettings()
    {
        _desktop.CloseAll();
        _desktop.ShowSettings("remote");
    }

    private async Task DisconnectAsync(int id)
    {
        await Context.RunAsync("remote", () => Context.Runtime.Remote.Disconnect(_desktop.Session.Identity, id));
        Refresh();
        Context.Host.Log("desktop remote connection ended");
    }
}
