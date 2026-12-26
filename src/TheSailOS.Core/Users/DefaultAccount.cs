namespace TheSailOS.Core.Users;

/// <summary>
/// The user of a live system, and the first one of a new system if nobody types anything else. Everybody can read this
/// password here, so <see cref="Network.Remote.RemoteAccess"/> lets nobody in with it.
/// </summary>
public static class DefaultAccount
{
    public const string Name = "thesail";
    public const string Password = "thesail";

    public static bool Is(string name, string password) =>
        string.Equals(name, Name, StringComparison.OrdinalIgnoreCase) && password == Password;
}
