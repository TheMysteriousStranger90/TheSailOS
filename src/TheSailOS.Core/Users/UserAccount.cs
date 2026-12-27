using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Users;

public sealed record UserAccount
{
    public required string Name { get; init; }

    public required string PasswordHash { get; init; }

    public required IReadOnlyList<string> Groups { get; init; }

    public required DateTimeOffset PasswordChanged { get; init; }

    /// <summary>The user has to choose a new password before the next session starts.</summary>
    public bool MustChangePassword { get; init; }

    public bool IsDisabled { get; init; }

    /// <summary>Wrong passwords since the last successful login.</summary>
    public int Failures { get; init; }

    public DateTimeOffset LockedUntil { get; init; }

    public Identity Identity => new(Name, Groups);

    public SailPath HomeDirectory => UserDirectory.HomeOf(Name);
}
