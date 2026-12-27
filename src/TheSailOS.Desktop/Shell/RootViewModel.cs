using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell.Picking;

namespace TheSailOS.Desktop.Shell;

/// <summary>Everything on the screen: the setup of a disk, the login, or the desktop of a session with a lock or a question over it.</summary>
public sealed partial class RootViewModel : ObservableObject
{
    private static readonly TimeSpan s_grantTime = TimeSpan.FromMinutes(5);

    private readonly DesktopContext _context;

    /// <summary>The session of the shell the desktop was started from. It goes on after the desktop.</summary>
    private readonly ShellSession? _borrowed;
    private SessionEntry? _entry;
    private long _lastInput;
    private string? _grantedBy;
    private long _grantEnd;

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
            // Nothing is on the screen yet, so nobody notices that this looks at the disks.
            if (context.Runtime.FindSetupDisks() is { Count: > 0 } disks)
            {
                context.Apply(context.DefaultPreferences);
                Setup = new SetupViewModel(context, disks, StartLive, () => TurnOffAsync(isRestart: true));
                context.Host.Log("desktop setup");
            }
            else
            {
                StartLive();
            }
        }
        else
        {
            ShowSignIn();
        }
    }

    /// <summary>Raised when the desktop was started by a shell and its user leaves.</summary>
    public event EventHandler? ExitRequested;

    public DesktopContext Context => _context;

    public Localizer L => _context.Localizer;

    /// <summary>
    /// The administrator who has allowed changes of the system for a few minutes, or <see langword="null"/>. It ends
    /// with a lock, with the session, and when the administrator loses the rights.
    /// </summary>
    public string? GrantedBy =>
        _grantedBy is { } name
        && _context.Runtime.Clock.GetTimestamp() < _grantEnd
        && _context.Runtime.System.Users.Find(name) is { IsDisabled: false, Identity.IsAdministrator: true }
            ? name
            : null;

    [ObservableProperty]
    public partial SignInViewModel? SignIn { get; private set; }

    /// <summary>Shown before the desktop while the system has no disk but could have one.</summary>
    [ObservableProperty]
    public partial SetupViewModel? Setup { get; private set; }

    [ObservableProperty]
    public partial DesktopViewModel? Desktop { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopVisible))]
    public partial LockViewModel? Lock { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopEnabled))]
    public partial DialogViewModel? Dialog { get; private set; }

    /// <summary>The window for choosing a file, while one is needed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopEnabled))]
    public partial FilePickerViewModel? Picker { get; private set; }

    /// <summary>Shown over everything while the machine turns itself off.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDesktopEnabled))]
    public partial string? Farewell { get; private set; }

    /// <summary>Nothing of the desktop can be seen or reached with Tab while it is locked.</summary>
    public bool IsDesktopVisible => Lock is null;

    public bool IsDesktopEnabled => Dialog is null && Picker is null && Farewell is null;

    /// <summary>The user has touched the mouse or the keyboard.</summary>
    public void NoteInput()
    {
        _lastInput = _context.Runtime.Clock.GetTimestamp();
        _context.Runtime.Memory.NoteActivity();
    }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        SignIn?.Refresh();
        Setup?.Refresh();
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
            && _context.Runtime.Clock.GetElapsedTime(_lastInput) > TimeSpan.FromMinutes(minutes))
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
            Picker?.Cancel();
            EndGrant();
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
        Picker?.Cancel();
        EndGrant();
        Desktop = null;
        _context.Runtime.Screen.SetOwner(null);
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

    /// <summary>Asks for a text, such as a name.</summary>
    /// <param name="title">The question.</param>
    /// <param name="text">What it is about.</param>
    /// <param name="initial">What stands in the field at first.</param>
    /// <param name="acceptText">The button.</param>
    /// <param name="required">What has to be typed to go on, for things that cannot be undone.</param>
    /// <param name="mayBeEmpty">Whether no text is an answer too.</param>
    /// <returns>The text, or <see langword="null"/>.</returns>
    public async Task<string?> AskTextAsync(string title, string text, string initial, string acceptText, string? required = null, bool mayBeEmpty = false)
    {
        if (Desktop is not { } desktop)
        {
            return null;
        }

        var dialog = new DialogViewModel(_context, desktop.Session, title, text, acceptText) { HasInput = true, RequiredInput = required, MayBeEmpty = mayBeEmpty, Input = initial };
        return await ShowAsync(dialog) ? dialog.Input.Trim() : null;
    }

    /// <summary>Lets the user choose a file.</summary>
    /// <param name="directory">Where to begin, or <see langword="null"/> for the documents.</param>
    /// <param name="isWanted">Which files fit.</param>
    /// <returns>The file, or <see langword="null"/>.</returns>
    public async Task<SailPath?> ChooseFileAsync(SailPath? directory, Func<FileEntry, bool> isWanted)
    {
        if (Desktop is not { } desktop)
        {
            return null;
        }

        Picker?.Cancel();
        var picker = new FilePickerViewModel(desktop, isWanted);
        Picker = picker;
        _context.Host.Log("desktop picker");
        _ = picker.ShowAsync(directory ?? desktop.Session.Resolve("~/Documents"));
        try
        {
            return await picker.Answer;
        }
        finally
        {
            if (Picker == picker)
            {
                Picker = null;
                Desktop?.RequestFocus();
            }
        }
    }

    /// <summary>
    /// Asks whether something may be done that changes the system for everybody. Administrators only confirm it,
    /// others need the name and the password of one.
    /// </summary>
    /// <returns>The name of the administrator, or <see langword="null"/> if it is not allowed.</returns>
    public async Task<string?> ApproveAsync(string action)
    {
        if (Desktop is not { } desktop)
        {
            return null;
        }

        TextSet texts = _context.Texts;
        bool isAdministrator = desktop.Session.Identity.IsAdministrator;
        string text = TextSet.Format(isAdministrator ? texts.ApprovalOwn : texts.ApprovalText, action);
        var dialog = new DialogViewModel(_context, desktop.Session, texts.ApprovalTitle, text, texts.Allow) { Action = isAdministrator ? null : action };
        return await ShowAsync(dialog) ? dialog.Approver ?? desktop.Session.UserName : null;
    }

    /// <summary>Asks once for several changes, so that nobody has to type a password for each of them.</summary>
    public async Task GrantAsync(string action)
    {
        if (await ApproveAsync(action) is { } administrator)
        {
            _grantedBy = administrator;
            ExtendGrant();
        }
    }

    /// <summary>Somebody is still changing the system.</summary>
    public void ExtendGrant() =>
        _grantEnd = _context.Runtime.Clock.GetTimestamp() + (long)(s_grantTime.TotalSeconds * _context.Runtime.Clock.TimestampFrequency);

    public void EndGrant() => _grantedBy = null;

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
                Desktop?.RequestFocus();
            }
        }
    }

    private void ShowSignIn()
    {
        _context.Apply(_context.DefaultPreferences);
        SignIn = new SignInViewModel(_context, Start);
        _context.Host.Log("desktop login");
    }

    private void StartLive() => Start(_context.SignIn.StartLiveSession());

    private void Start(ShellSession session)
    {
        SignIn = null;
        Setup = null;
        NoteInput();
        if (session != _borrowed)
        {
            _entry = _context.Runtime.Sessions.Add(session, console: 1);
        }

        // Before anything of this user is drawn.
        _context.Runtime.Screen.SetOwner(session.UserName);
        Desktop = new DesktopViewModel(_context, session, this);
        _context.Host.Log("desktop session started");
    }

    private void Unlock()
    {
        Lock = null;
        Desktop?.RequestFocus();
        NoteInput();
        _context.Host.Log("desktop unlocked");
    }
}
