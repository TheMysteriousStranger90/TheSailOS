using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Network;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

public sealed partial class NetworkPanelViewModel : PanelViewModel
{
    private readonly RootViewModel _root;

    public NetworkPanelViewModel(DesktopContext context, RootViewModel root)
        : base(context)
    {
        _root = root;
        Refresh();
    }

    public override string Id => "network";

    [ObservableProperty]
    public partial string Status { get; private set; } = "";

    [ObservableProperty]
    public partial string? Address { get; private set; }

    [ObservableProperty]
    public partial string? Gateway { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleText))]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial bool IsBusy { get; private set; }

    public string ToggleText => IsOn ? Context.Texts.TurnOff : Context.Texts.TurnOn;

    public override void Refresh()
    {
        NetworkStatus status = Context.Runtime.NetworkControl.GetStatus();
        IsOn = Context.Runtime.IsNetworkOn;

        // ToString: the kernel cannot print an address inside an interpolated string.
        Address = status.Address?.ToString();
        Gateway = status.Gateway?.ToString();
        Status = Describe(Context, status);
    }

    internal static string Describe(DesktopContext context, NetworkStatus status) =>
        status.Address is not null ? context.Texts.NetworkConnected
        : !context.Runtime.IsNetworkOn ? context.Texts.NetworkOff
        : status.Device is null ? context.Texts.NetworkNoCard
        : !status.IsLinkUp ? context.Texts.NetworkNoCable
        : context.Texts.NetworkConnecting;

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private async Task ToggleAsync()
    {
        bool turnOn = !IsOn;
        if (await _root.ApproveAsync(turnOn ? Context.Texts.TurnNetworkOn : Context.Texts.TurnNetworkOff) is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await Context.RunAsync("network-switch", () =>
            {
                Context.Runtime.SwitchNetwork(turnOn);
                return true;
            });
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException)
        {
            _root.Desktop?.Notifications.Add(exception.Message, isImportant: true);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    private bool CanToggle() => !IsBusy;
}
