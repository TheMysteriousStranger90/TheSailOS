using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>The way into a session: a password, the first user of a new system, or a live system.</summary>
public sealed partial class SignInViewModel : ObservableObject
{
    private readonly DesktopContext _context;
    private readonly Action<ShellSession> _signedIn;
    private UserAccount? _account;

    public SignInViewModel(DesktopContext context, Action<ShellSession> signedIn)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _signedIn = signedIn;
        Stage = context.SignIn.IsLive ? SignInStage.Live
            : context.SignIn.NeedsFirstUser ? SignInStage.FirstUser
            : SignInStage.Password;
        Refresh();
    }

    public Localizer L => _context.Localizer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Hint), nameof(ButtonText), nameof(HasName), nameof(HasPassword), nameof(HasRepeated), nameof(PasswordLabel))]
    public partial SignInStage Stage { get; private set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string Repeated { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>The layout when it is not the English one: nobody sees what they type into a password.</summary>
    [ObservableProperty]
    public partial string? KeyboardWarning { get; private set; }

    public bool HasName => Stage is SignInStage.Password or SignInStage.FirstUser;

    public bool HasPassword => Stage != SignInStage.Live;

    public bool HasRepeated => Stage is SignInStage.FirstUser or SignInStage.NewPassword;

    public string PasswordLabel => Stage == SignInStage.NewPassword ? _context.Texts.NewPassword : _context.Texts.Password;

    public string Title => Stage switch
    {
        SignInStage.FirstUser => _context.Texts.FirstUserTitle,
        SignInStage.NewPassword => _context.Texts.ChangePasswordTitle,
        _ => _context.Texts.Welcome,
    };

    public string? Hint => Stage switch
    {
        SignInStage.Live => _context.Texts.LiveHint,
        SignInStage.FirstUser => _context.Texts.FirstUserHint,
        SignInStage.NewPassword => _context.Texts.ChangePasswordHint,
        _ => null,
    };

    public string ButtonText => IsBusy ? _context.Texts.Checking : Stage switch
    {
        SignInStage.Live => _context.Texts.StartLive,
        SignInStage.FirstUser => _context.Texts.CreateUser,
        SignInStage.NewPassword => _context.Texts.ChangePassword,
        _ => _context.Texts.SignIn,
    };

    /// <summary>Called from time to time: the layout can be switched with Alt+Shift, and other consoles work too.</summary>
    public void Refresh()
    {
        if (Stage == SignInStage.FirstUser && !IsBusy && !_context.SignIn.NeedsFirstUser)
        {
            // Somebody was faster on another console.
            Stage = SignInStage.Password;
            Password = "";
            Repeated = "";
            Message = null;
        }

        KeyboardLayoutDefinition layout = _context.Runtime.Keyboard.Current;
        KeyboardWarning = layout == KeyboardLayouts.English ? null : $"{_context.Texts.KeyboardLayout}: {layout.Code.ToUpperInvariant()}";
    }

    /// <summary>The language of the login only; users choose their own.</summary>
    [RelayCommand]
    private void ChooseLanguage(InterfaceLanguage language)
    {
        _context.Localizer.Language = language;
        Message = null;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(ButtonText));
        OnPropertyChanged(nameof(PasswordLabel));
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        string name = Name.Trim();
        string password = Password;
        string repeated = Repeated;
        if (Stage == SignInStage.Password && name.Length == 0)
        {
            return;
        }

        IsBusy = true;
        Message = null;
        try
        {
            ShellSession? session = null;
            switch (Stage)
            {
                case SignInStage.Live:
                    session = _context.SignIn.StartLiveSession();
                    break;

                case SignInStage.Password:
                    (session, LoginResult result) = await _context.RunAsync("login", () => _context.SignIn.SignIn(name, password));
                    Show(result);
                    break;

                case SignInStage.FirstUser:
                    (session, AccountProblem? nameProblem) =
                        await _context.RunAsync("login", () => _context.SignIn.CreateFirstUser(name, password, repeated));
                    Show(nameProblem);
                    break;

                case SignInStage.NewPassword:
                    (session, AccountProblem? problem) =
                        await _context.RunAsync("login", () => _context.SignIn.ChangePassword(_account!, password, repeated));
                    Show(problem);
                    break;
            }

            if (session is not null)
            {
                _signedIn(session);
            }
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            // Whatever goes wrong, there is no session.
            Message = exception.Message;
        }
        finally
        {
            Password = "";
            Repeated = "";
            IsBusy = false;
        }
    }

    private bool CanSubmit() => !IsBusy;

    private void Show(LoginResult result)
    {
        switch (result.Status)
        {
            case LoginStatus.PasswordChangeRequired:
                _account = result.Account;
                Stage = SignInStage.NewPassword;
                break;
            case LoginStatus.Locked:
                Message = TextSet.Format(_context.Texts.LockedFor, _context.Texts.FormatDelay(result.LockedFor));
                break;
            case LoginStatus.Rejected:
                Message = _context.Texts.WrongLogin;
                break;
        }
    }

    private void Show(AccountProblem? problem)
    {
        if (problem is { } known)
        {
            Message = _context.Texts.Describe(known, _context.Runtime.System.Settings.MinimumPasswordLength);
        }
    }
}
