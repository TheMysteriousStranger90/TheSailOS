using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>Everything on the screen: the login, or the desktop of a session with a lock or a question over it.</summary>
public sealed partial class RootViewModel : ObservableObject
{
    private readonly DesktopContext _context;

    /// <summary>The session of the shell the desktop was started from. It goes on after the desktop.</summary>
    private readonly ShellSession? _borrowed;
    private SessionEntry? _entry;
    private DateTimeOffset _lastInput;

    /// <param name="context">The services.</param>
    /// <param name="session">The session of a shell that starts the desktop, or <see langword="null"/> to begin with the login.</param>
    public RootViewModel(DesktopContext context, ShellSession? session = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _borrowed = session;
        NoteInput();
        if (session is not null)
        {
            Start(session);
        }
        else if (context.SignIn.IsLive)
        {
            Start(context.SignIn.StartLiveSession());
        }
        else
        {
            ShowSignIn();
        }
    }

    /// <summary>Raised when the desktop was started by a shell and its user leaves.</summary>
    public event EventHandler? ExitRequested;

    public Localizer L => _context.Localizer;

    [ObservableProperty]
    public partial SignInViewModel? SignIn { get; private set; }

    [ObservableProperty]
    public partial DesktopViewModel? Desktop { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopVisible))]
    public partial LockViewModel? Lock { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopEnabled))]
    public partial DialogViewModel? Dialog { get; private set; }

    /// <summary>Shown over everything while the machine turns itself off.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopEnabled))]
    public partial string? Farewell { get; private set; }

    /// <summary>Nothing of the desktop can be seen or reached with Tab while it is locked.</summary>
    public bool IsDesktopVisible => Lock is null;

    public bool IsDesktopEnabled => Dialog is null && Farewell is null;

    /// <summary>The user has touched the mouse or the keyboard.</summary>
    public void NoteInput()
    {
        _lastInput = _context.Runtime.Clock.GetUtcNow();
        _context.Runtime.Memory.NoteActivity();
    }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        SignIn?.Refresh();
        Lock?.Refresh();
        if (Desktop is not { } desktop)
        {
            return;
        }

        if (!desktop.Session.IsActive)
        {
            // An administrator has ended the session or disabled the account.
            SignOut();
            return;
        }

        desktop.Refresh();
        int minutes = _context.Runtime.System.Settings["desktop.lock-minutes"];
        if (Lock is null && Farewell is null && minutes > 0 && !_context.SignIn.IsLive
            && _context.Runtime.Clock.GetUtcNow() - _lastInput > TimeSpan.FromMinutes(minutes))
        {
            desktop.Lock();
        }
    }

    public void LockNow()
    {
        if (Desktop is { } desktop && Lock is null)
        {
            // A question that was left open must not be answered by somebody else later.
            Dialog?.Cancel();
            Lock = new LockViewModel(_context, desktop.Session, Unlock);
            Lock.Refresh();
            _context.Host.Log("desktop locked");
        }
    }

    public void SignOut()
    {
        if (Desktop is not { } desktop)
        {
            return;
        }

        Dialog?.Cancel();
        Desktop = null;
        Lock = null;
        desktop.Dispose();
        if (_entry is { } entry)
        {
            _entry = null;
            entry.Session.End();
            _context.Runtime.Sessions.Remove(entry);
        }

        _context.Host.Log("desktop session ended");
        if (_borrowed is not null)
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            ShowSignIn();
        }
    }

    /// <summary>Asks a question with the answers yes and cancel.</summary>
    public Task<bool> AskAsync(string title, string text, string acceptText) =>
        Desktop is { } desktop ? ShowAsync(new DialogViewModel(_context, desktop.Session, title, text, acceptText)) : Task.FromResult(false);

    /// <summary>
    /// Asks whether something may be done that changes the system for everybody. Administrators only confirm it,
    /// others need the name and the password of one.
    /// </summary>
    public Task<bool> ApproveAsync(string action)
    {
        if (Desktop is not { } desktop)
        {
            return Task.FromResult(false);
        }

        TextSet texts = _context.Texts;
        bool isAdministrator = desktop.Session.Identity.IsAdministrator;
        string text = TextSet.Format(isAdministrator ? texts.ApprovalOwn : texts.ApprovalText, action);
        return ShowAsync(new DialogViewModel(_context, desktop.Session, texts.ApprovalTitle, text, texts.Allow) { Action = isAdministrator ? null : action });
    }

    [RelayCommand]
    public async Task TurnOffAsync(bool isRestart)
    {
        Farewell = _context.Texts.TurningOff;
        _context.Host.Log(isRestart ? "desktop restarts" : "desktop shuts down");
        try
        {
            await _context.RunAsync("power", () =>
            {
                if (isRestart)
                {
                    _context.Power.Restart();
                }
                else
                {
                    _context.Power.Shutdown();
                }

                return true;
            });
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            Desktop?.Notifications.Add(exception.Message, isImportant: true);
        }
        finally
        {
            Farewell = null;
        }
    }

    private async Task<bool> ShowAsync(DialogViewModel dialog)
    {
        Dialog?.Cancel();
        Dialog = dialog;
        _context.Host.Log(dialog.NeedsAccount ? "desktop asks for an administrator" : "desktop asks");
        try
        {
            return await dialog.Answer;
        }
        finally
        {
            if (Dialog == dialog)
            {
                Dialog = null;
            }
        }
    }

    private void ShowSignIn()
    {
        _context.Apply(_context.DefaultPreferences);
        SignIn = new SignInViewModel(_context, Start);
        _context.Host.Log("desktop login");
    }

    private void Start(ShellSession session)
    {
        SignIn = null;
        NoteInput();
        if (session != _borrowed)
        {
            _entry = _context.Runtime.Sessions.Add(session, console: 1);
        }

        Desktop = new DesktopViewModel(_context, session, this);
        _context.Host.Log("desktop session started");
    }

    private void Unlock()
    {
        Lock = null;
        NoteInput();
        _context.Host.Log("desktop unlocked");
    }
}
