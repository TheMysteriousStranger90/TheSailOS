namespace TheSailOS.Core.Users;

public enum LoginStatus
{
    Success,

    /// <summary>The password is right, but a session starts only after it was changed.</summary>
    PasswordChangeRequired,

    /// <summary>Wrong name or password. Which of the two is not told.</summary>
    Rejected,

    /// <summary>Too many wrong passwords. The password was not even looked at.</summary>
    Locked,
}

/// <param name="Status">What happened.</param>
/// <param name="Account">The account when the password was right.</param>
/// <param name="LockedFor">How long to wait when locked.</param>
public sealed record LoginResult(LoginStatus Status, UserAccount? Account = null, TimeSpan LockedFor = default);
