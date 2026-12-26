namespace TheSailOS.Core.Network.Web;

/// <summary>Why something could not be loaded.</summary>
public enum WebFailure
{
    /// <summary>Not an address that can be loaded.</summary>
    InvalidAddress,

    /// <summary>Nobody knows the name of the server.</summary>
    UnknownServer,

    /// <summary>The server does not answer or refuses the connection.</summary>
    NoConnection,

    /// <summary>The server cannot prove who it is.</summary>
    NotTrusted,

    /// <summary>The server stopped answering.</summary>
    TimedOut,

    /// <summary>The server answered with an error, such as 404.</summary>
    Refused,

    /// <summary>More than is allowed.</summary>
    TooLarge,

    /// <summary>The answer makes no sense or was cut off.</summary>
    Broken,
}
