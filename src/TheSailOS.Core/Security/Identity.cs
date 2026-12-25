namespace TheSailOS.Core.Security;

/// <summary>Who is asking: a user name and the groups of that user.</summary>
public sealed record Identity(string Name, IReadOnlyList<string> Groups)
{
    public const string AdministratorsGroup = "administrators";

    public const string UsersGroup = "users";

    /// <summary>Owns the files of the system itself. Nobody can log in with this name.</summary>
    public const string SystemName = "system";

    public bool IsAdministrator => IsInGroup(AdministratorsGroup);

    public bool Is(string name) => Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    public bool IsInGroup(string group) => Groups.Contains(group, StringComparer.OrdinalIgnoreCase);
}
