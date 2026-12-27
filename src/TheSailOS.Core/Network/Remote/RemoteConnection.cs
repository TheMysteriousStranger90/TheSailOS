namespace TheSailOS.Core.Network.Remote;

/// <summary>Somebody who has logged in from another machine.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Protocol">How it came in.</param>
/// <param name="Address">Where it came from.</param>
/// <param name="UserName">Who it is.</param>
/// <param name="Started">Since when.</param>
/// <param name="Close">Ends it.</param>
public sealed record RemoteConnection(int Id, RemoteProtocol Protocol, string Address, string UserName, DateTimeOffset Started, Action Close);
