using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Users;

/// <summary>
/// The ways to a session, used by the login of the console and by the one of the desktop. Hashing a password
/// takes a while on purpose, so the desktop calls the methods with passwords on another thread.
/// </summary>
public sealed class SignInService(SailSystem system)
{
    public bool IsLive => system.IsLive;

    /// <summary>Nobody can log in yet: the first administrator has to be created.</summary>
    public bool NeedsFirstUser => !system.IsLive && system.NeedsSetup;

    /// <summary>A session on a live system, which has no passwords.</summary>
    public ShellSession StartLiveSession()
    {
        if (!system.IsLive)
        {
            throw new InvalidOperationException("Only a live system logs in without a password.");
        }

        lock (system.Store.SyncRoot)
        {
            if (system.Users.Find(DefaultAccount.Name) is null)
            {
                // This is not a hash, so no password fits.
                system.Users.Add(new UserAccount
                {
                    Name = DefaultAccount.Name,
                    PasswordHash = "-",
                    Groups = [Identity.UsersGroup, Identity.AdministratorsGroup],
                    PasswordChanged = DateTimeOffset.UnixEpoch,
                });
            }
        }

        return Start(DefaultAccount.Name);
    }

    /// <summary>Checks a password.</summary>
    /// <returns>The session if there is nothing left to do, and what happened.</returns>
    public (ShellSession? Session, LoginResult Result) SignIn(string name, string password)
    {
        LoginResult result = system.Authenticator.Login(name, password);
        return (result.Status == LoginStatus.Success ? Start(result.Account!.Name, password) : null, result);
    }

    /// <summary>Replaces a password that has to be changed and starts the session.</summary>
    /// <param name="account">The account <see cref="SignIn"/> has just returned: its owner knows the old password.</param>
    /// <param name="password">The new password.</param>
    /// <param name="repeated">The new password again.</param>
    public (ShellSession? Session, AccountProblem? Problem) ChangePassword(UserAccount account, string password, string repeated)
    {
        ArgumentNullException.ThrowIfNull(account);
        return ReplacePassword(account, password, repeated) is { } problem ? (null, problem) : (Start(account.Name), null);
    }

    /// <summary>Changes the password of a user who is logged in.</summary>
    /// <param name="session">The user.</param>
    /// <param name="current">The password now, because the user may have left the desktop open.</param>
    /// <param name="password">The new password.</param>
    /// <param name="repeated">The new password again.</param>
    /// <returns>Whether the old password was right, and what is wrong with the new one.</returns>
    public (LoginResult Login, AccountProblem? Problem) ReplacePassword(ShellSession session, string current, string password, string repeated)
    {
        LoginResult login = Unlock(session, current);
        return (login, login.Account is { } account ? ReplacePassword(account, password, repeated) : null);
    }

    /// <summary>Creates the first administrator and starts the session.</summary>
    /// <param name="name">The name. Without one it is that of <see cref="DefaultAccount"/>.</param>
    /// <param name="password">The password. The default account gets the default one if there is none.</param>
    /// <param name="repeated">The password again.</param>
    public (ShellSession? Session, AccountProblem? Problem) CreateFirstUser(string name, string password, string repeated)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0)
        {
            name = DefaultAccount.Name;
        }

        if (password.Length == 0 && repeated.Length == 0 && name.Equals(DefaultAccount.Name, StringComparison.OrdinalIgnoreCase))
        {
            password = repeated = DefaultAccount.Password;
        }

        AccountProblem? problem = UserNames.Check(name)
            ?? (DefaultAccount.Is(name, password) ? null : system.PasswordPolicy.Check(name, password))
            ?? (password == repeated ? null : AccountProblem.PasswordsDiffer);
        if (problem is not null)
        {
            return (null, problem);
        }

        CreateFirstUser(name, password);
        return (Start(name, password), null);
    }

    /// <summary>Whether the password belongs to the user of a locked session.</summary>
    public LoginResult Unlock(ShellSession session, string password)
    {
        ArgumentNullException.ThrowIfNull(session);
        return system.Authenticator.Login(session.UserName, password);
    }

    /// <summary>Whether an administrator allows something that the user of a session may not do.</summary>
    /// <returns>The result of the login; <see cref="LoginStatus.Rejected"/> also if the account is no administrator.</returns>
    public LoginResult Approve(ShellSession session, string name, string password, string action)
    {
        ArgumentNullException.ThrowIfNull(session);
        LoginResult result = system.Authenticator.Login(name, password);
        if (result.Status != LoginStatus.Success)
        {
            return result;
        }

        if (!result.Account!.Identity.IsAdministrator)
        {
            return new LoginResult(LoginStatus.Rejected);
        }

        system.Log.Write(EventLevel.Info, result.Account.Name, $"Allowed {session.UserName}: {action}");
        return result;
    }

    internal AccountProblem? FindProblem(UserAccount account, string password) =>
        PasswordHasher.Verify(password, account.PasswordHash) ? AccountProblem.PasswordUnchanged : system.PasswordPolicy.Check(account.Name, password);

    private AccountProblem? ReplacePassword(UserAccount account, string password, string repeated)
    {
        AccountProblem? problem = FindProblem(account, password) ?? (password == repeated ? null : AccountProblem.PasswordsDiffer);
        if (problem is null)
        {
            SetPassword(account.Name, password);
        }

        return problem;
    }

    internal void SetPassword(string name, string password)
    {
        system.Users.SetPassword(name, password);
        system.Log.Write(EventLevel.Info, name, "Password changed");
    }

    internal void CreateFirstUser(string name, string password)
    {
        system.Users.CreateFirstAdministrator(name, password);
        system.Log.Write(EventLevel.Info, name, "First administrator created");
    }

    /// <param name="name">The user.</param>
    /// <param name="password">The password they typed, if they did.</param>
    internal ShellSession Start(string name, string password = "")
    {
        system.Log.Write(EventLevel.Info, name, "Session started");
        return new ShellSession(system.Users, name) { HasDefaultPassword = DefaultAccount.Is(name, password) };
    }
}
