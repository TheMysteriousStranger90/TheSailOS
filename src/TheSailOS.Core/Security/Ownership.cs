namespace TheSailOS.Core.Security;

/// <summary>Who owns a file or directory and who may use it.</summary>
public sealed record Ownership(string Owner, string Group, PermissionSet Permissions)
{
    /// <summary>Administrators may do everything. For the others exactly one of the three classes applies, as in Unix.</summary>
    public bool Allows(Identity identity, Access access)
    {
        ArgumentNullException.ThrowIfNull(identity);

        if (identity.IsAdministrator)
        {
            return true;
        }

        Access granted = identity.Is(Owner) ? Permissions.Owner
            : identity.IsInGroup(Group) ? Permissions.Group
            : Permissions.Others;
        return (granted & access) == access;
    }
}
