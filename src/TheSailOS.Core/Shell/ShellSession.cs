using System.Collections.Concurrent;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell;

/// <summary>What one logged-in user is doing. The account is looked up every time, so lost rights are lost at once.</summary>
public sealed class ShellSession
{
    private readonly UserDirectory _users;
    private readonly ShellSession? _parent;
    private string _userName;
    private volatile bool _isEnded;

    public ShellSession(UserDirectory users, string userName)
    {
        ArgumentNullException.ThrowIfNull(users);

        _users = users;
        _userName = userName;
        Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Variables = new Dictionary<string, string>(StringComparer.Ordinal);
        Jobs = new JobTable();
        History = new CommandHistory();
        Messages = new ConcurrentQueue<string>();
        CurrentDirectory = Account.HomeDirectory;
    }

    private ShellSession(ShellSession parent)
    {
        _users = parent._users;
        _parent = parent;
        _userName = parent.UserName;
        Aliases = new Dictionary<string, string>(parent.Aliases, StringComparer.OrdinalIgnoreCase);
        Variables = new Dictionary<string, string>(parent.Variables, StringComparer.Ordinal);
        Jobs = parent.Jobs;
        History = parent.History;
        Messages = parent.Messages;
        CurrentDirectory = parent.CurrentDirectory;
        IsAway = parent.IsAway;
        LastExitCode = parent.LastExitCode;
    }

    public string UserName => _parent?.UserName ?? _userName;

    public UserAccount Account => _users.Get(UserName);

    public Identity Identity => Account.Identity;

    public SailPath CurrentDirectory { get; set; }

    /// <summary>Texts that replace the first word of a command.</summary>
    public Dictionary<string, string> Aliases { get; }

    public Dictionary<string, string> Variables { get; }

    public JobTable Jobs { get; }

    /// <summary>Whether the user sees the desktop, which says many things itself and in the language of the user.</summary>
    public bool ShowsDesktop { get; set; }

    /// <summary>Whether nobody needs to be at the machine: the user types on another one, or it is a task that runs by itself.</summary>
    public bool IsAway { get; init; }

    /// <summary>Whether the user came in with the password of <see cref="DefaultAccount"/>, which everybody knows.</summary>
    public bool HasDefaultPassword { get; init; }

    public CommandHistory History { get; }

    /// <summary>What other parts of the system have to tell this user, for example that a timer has run out.</summary>
    public ConcurrentQueue<string> Messages { get; }

    /// <summary><c>$?</c>.</summary>
    public int LastExitCode { get; set; }

    /// <summary>False after a logout, or when the account was deleted or disabled meanwhile.</summary>
    public bool IsActive => _parent?.IsActive ?? (!_isEnded && _users.Find(UserName) is { IsDisabled: false });

    /// <summary>The current directory for the prompt, with ~ for the home directory.</summary>
    public string DisplayDirectory
    {
        get
        {
            SailPath home = Account.HomeDirectory;
            return CurrentDirectory.IsWithin(home) ? "~" + CurrentDirectory.Value[home.Value.Length..] : CurrentDirectory.Value;
        }
    }

    /// <summary>Ends the session, also when a script or a job asks for it.</summary>
    public void End()
    {
        if (_parent is not null)
        {
            _parent.End();
            return;
        }

        _isEnded = true;
        Jobs.CancelAll();
    }

    /// <summary>A copy for a script or a job: it may change its variables and directory without affecting this session.</summary>
    public ShellSession Fork() => new(this);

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
        SailPath oldHome = UserDirectory.HomeOf(UserName);
        SailPath newHome = UserDirectory.HomeOf(newName);
        for (ShellSession? session = this; session is not null; session = session._parent)
        {
            session._userName = newName;
            if (session.CurrentDirectory.IsWithin(oldHome))
            {
                session.CurrentDirectory = newHome;
            }
        }
    }
}
