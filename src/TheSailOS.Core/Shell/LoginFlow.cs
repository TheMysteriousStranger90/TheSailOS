using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell;

/// <summary>
/// Leads from a started system to a session: creates the first administrator, asks for name and password,
/// and does not start a session before an expired password was changed.
/// </summary>
public sealed class LoginFlow(SailSystem system, ShellTerminal terminal)
{
    private const string LiveUser = "live";

    /// <summary>One attempt.</summary>
    /// <returns>The session, or <see langword="null"/> if the attempt failed.</returns>
    public ShellSession? Run()
    {
        try
        {
            return Attempt();
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Whatever goes wrong, there is no session.
            terminal.Error.WriteLine(exception.Message);
            return null;
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C at one of the questions.
            return null;
        }
    }

    private ShellSession? Attempt()
    {
        if (system.IsLive)
        {
            return StartLiveSession();
        }

        if (system.NeedsSetup)
        {
            return CreateFirstAdministrator() is { } created ? Start(created) : null;
        }

        string name = terminal.Prompt.ReadLine("User: ").Trim();
        if (name.Length == 0)
        {
            return null;
        }

        LoginResult result = system.Authenticator.Login(name, terminal.Prompt.ReadSecret("Password: "));
        switch (result.Status)
        {
            case LoginStatus.Success:
                return Start(result.Account!.Name);

            case LoginStatus.PasswordChangeRequired:
                terminal.Output.WriteLine("You have to choose a new password first.");
                return ReadNewPassword(result.Account!) ? Start(result.Account!.Name) : null;

            case LoginStatus.Locked:
                terminal.Error.WriteLine($"Too many wrong passwords. Try again in {DescribeTime(result.LockedFor)}.");
                return null;

            case LoginStatus.Rejected:
            default:
                terminal.Error.WriteLine("Wrong name or password.");
                return null;
        }
    }

    /// <summary>Asks for a new password twice and stores it.</summary>
    /// <returns>Whether the password was changed.</returns>
    internal bool ReadNewPassword(UserAccount account)
    {
        string password = terminal.Prompt.ReadSecret("New password: ");
        if (PasswordHasher.Verify(password, account.PasswordHash))
        {
            terminal.Error.WriteLine("This is the current password. Choose another one.");
            return false;
        }

        if (!Accept(account.Name, password))
        {
            return false;
        }

        system.Users.SetPassword(account.Name, password);
        system.Log.Write(EventLevel.Info, account.Name, "Password changed");
        terminal.Output.WriteLine("Password changed.");
        return true;
    }

    private static string DescribeTime(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{Math.Ceiling(time.TotalSeconds):0} s" : $"{Math.Ceiling(time.TotalMinutes):0} min";

    private string? CreateFirstAdministrator()
    {
        terminal.Output.WriteLine("Welcome to TheSailOS. Create the first user; it will be an administrator.");
        string name = terminal.Prompt.ReadLine("User name: ").Trim();
        if (UserNames.FindProblem(name) is { } problem)
        {
            terminal.Error.WriteLine(problem);
            return null;
        }

        string password = terminal.Prompt.ReadSecret("Password: ");
        if (!Accept(name, password))
        {
            return null;
        }

        system.Users.CreateFirstAdministrator(name, password);
        system.Log.Write(EventLevel.Info, name, "First administrator created");
        return name;
    }

    /// <summary>Checks the rules, then asks to type the password again.</summary>
    private bool Accept(string userName, string password)
    {
        if (system.PasswordPolicy.FindProblem(userName, password) is { } problem)
        {
            terminal.Error.WriteLine(problem);
            return false;
        }

        if (terminal.Prompt.ReadSecret("Repeat the password: ") != password)
        {
            terminal.Error.WriteLine("The passwords differ.");
            return false;
        }

        return true;
    }

    private ShellSession StartLiveSession()
    {
        lock (system.Store.SyncRoot)
        {
            CreateLiveUser();
        }

        terminal.Output.WriteLine("Live system: everything is lost at shutdown. 'setupdisk' prepares a disk for TheSailOS.");
        return Start(LiveUser);
    }

    private void CreateLiveUser()
    {
        if (system.Users.Find(LiveUser) is null)
        {
            // A live system logs in by itself. This is not a hash, so no password fits.
            system.Users.Add(new UserAccount
            {
                Name = LiveUser,
                PasswordHash = "-",
                Groups = [Identity.UsersGroup, Identity.AdministratorsGroup],
                PasswordChanged = DateTimeOffset.UnixEpoch,
            });
        }
    }

    private ShellSession Start(string name)
    {
        system.Log.Write(EventLevel.Info, name, "Session started");
        return new ShellSession(system.Users, name);
    }
}
