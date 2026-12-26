using TheSailOS.Core.Security;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell;

/// <summary>
/// Leads from a started system to a session: creates the first administrator, asks for name and password,
/// and does not start a session before an expired password was changed.
/// </summary>
public sealed class LoginFlow(SailSystem system, ShellTerminal terminal)
{
    private readonly SignInService _signIn = new(system);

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
            return Welcome(CreateFirstAdministrator());
        }

        string name = terminal.Prompt.ReadLine("User: ").Trim();
        if (name.Length == 0)
        {
            return null;
        }

        (ShellSession? session, LoginResult result) = _signIn.SignIn(name, terminal.Prompt.ReadSecret("Password: "));
        switch (result.Status)
        {
            case LoginStatus.Success:
                return Welcome(session);

            case LoginStatus.PasswordChangeRequired:
                terminal.Output.WriteLine("You have to choose a new password first.");
                return ReadNewPassword(result.Account!) ? _signIn.Start(result.Account!.Name) : null;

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

        _signIn.SetPassword(account.Name, password);
        terminal.Output.WriteLine("Password changed.");
        return true;
    }

    private static string DescribeTime(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{Math.Ceiling(time.TotalSeconds):0} s" : $"{Math.Ceiling(time.TotalMinutes):0} min";

    /// <summary>Warns of the password that everybody knows.</summary>
    private ShellSession? Welcome(ShellSession? session)
    {
        if (session is { HasDefaultPassword: true })
        {
            terminal.Output.WriteLine("Your password is the default one, which everybody knows. Change it with 'passwd'. Until then nobody gets in over the network with it.");
        }

        return session;
    }

    private ShellSession? CreateFirstAdministrator()
    {
        terminal.Output.WriteLine("Welcome to TheSailOS. Create the first user; it will be an administrator.");
        string name = terminal.Prompt.ReadLine($"User name [{DefaultAccount.Name}]: ").Trim();
        if (name.Length == 0)
        {
            name = DefaultAccount.Name;
        }

        if (UserNames.FindProblem(name) is { } problem)
        {
            terminal.Error.WriteLine(problem);
            return null;
        }

        bool isDefault = name.Equals(DefaultAccount.Name, StringComparison.OrdinalIgnoreCase);
        string password = terminal.Prompt.ReadSecret(isDefault ? $"Password [{DefaultAccount.Password}]: " : "Password: ");
        if (isDefault && password.Length == 0)
        {
            password = DefaultAccount.Password;
        }

        if (!DefaultAccount.Is(name, password) && !Accept(name, password))
        {
            return null;
        }

        _signIn.CreateFirstUser(name, password);
        return _signIn.Start(name, password);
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
        ShellSession session = _signIn.StartLiveSession();
        terminal.Output.WriteLine("Live system: everything is lost at shutdown. 'setupdisk' prepares a disk for TheSailOS.");
        return session;
    }
}
