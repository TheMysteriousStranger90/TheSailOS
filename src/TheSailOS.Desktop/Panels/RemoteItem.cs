using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Panels;

/// <summary>Somebody who is logged in from another machine.</summary>
/// <param name="Id">The number of the connection.</param>
/// <param name="Title">Who and how.</param>
/// <param name="Address">From where.</param>
/// <param name="Disconnect">Ends it.</param>
public sealed record RemoteItem(int Id, string Title, string Address, IAsyncRelayCommand Disconnect)
{
    /// <summary>For tests.</summary>
    public string ButtonId => $"panel-disconnect-{Id}";
}
