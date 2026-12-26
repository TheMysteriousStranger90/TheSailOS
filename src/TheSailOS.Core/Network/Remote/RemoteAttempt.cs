namespace TheSailOS.Core.Network.Remote;

/// <summary>A login from another machine.</summary>
/// <param name="Time">When.</param>
/// <param name="Protocol">How.</param>
/// <param name="Address">From where.</param>
/// <param name="UserName">Who it was, or <see langword="null"/> if it was refused: people type passwords into the field for the name.</param>
public sealed record RemoteAttempt(DateTimeOffset Time, RemoteProtocol Protocol, string Address, string? UserName);
