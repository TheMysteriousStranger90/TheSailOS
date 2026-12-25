using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell;

/// <summary>What one logged-in user is doing. The account is looked up every time, so lost rights are lost at once.</summary>
public sealed class ShellSession
{
    private readonly UserDirectory _users;
    private bool _isEnded;

    public ShellSession(UserDirectory users, string userName)
    {
        ArgumentNullException.ThrowIfNull(users);

        _users = users;
        UserName = userName;
        CurrentDirectory = Account.HomeDirectory;
    }

    public string UserName { get; private set; }

    public UserAccount Account => _users.Get(UserName);

    public Identity Identity => Account.Identity;

    public SailPath CurrentDirectory { get; set; }

    /// <summary>False after a logout, or when the account was deleted or disabled meanwhile.</summary>
    public bool IsActive => !_isEnded && _users.Find(UserName) is { IsDisabled: false };

    /// <summary>The current directory for the prompt, with ~ for the home directory.</summary>
    public string DisplayDirectory
    {
        get
        {
            SailPath home = Account.HomeDirectory;
            return CurrentDirectory.IsWithin(home) ? "~" + CurrentDirectory.Value[home.Value.Length..] : CurrentDirectory.Value;
        }
    }

    public void End() => _isEnded = true;

    /// <summary>Interprets a path typed by the user. <c>~</c> is the home directory.</summary>
    public SailPath Resolve(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text == "~" ? Account.HomeDirectory
            : text.StartsWith("~/", StringComparison.Ordinal) ? SailPath.Parse(text[2..].Length == 0 ? "." : text[2..], Account.HomeDirectory)
            : SailPath.Parse(text, CurrentDirectory);
    }

    /// <summary>Continues under a new name after the account was renamed.</summary>
    internal void Follow(string newName)
    {
        bool wasAtHome = CurrentDirectory.IsWithin(UserDirectory.HomeOf(UserName));
        UserName = newName;
        if (wasAtHome)
        {
            CurrentDirectory = Account.HomeDirectory;
        }
    }
}
