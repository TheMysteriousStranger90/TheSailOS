using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>Covers the desktop until its user types the password. The windows behind it stay open.</summary>
public sealed partial class LockViewModel(DesktopContext context, ShellSession session, Action unlocked) : ObservableObject
{
    public Localizer L => context.Localizer;

    public string UserName => session.UserName;

    /// <summary>The user of a live system has no password.</summary>
    public bool HasPassword => !context.SignIn.IsLive;

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial string? KeyboardWarning { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UnlockCommand))]
    public partial bool IsBusy { get; private set; }

    public void Refresh()
    {
        KeyboardLayoutDefinition layout = context.Runtime.Keyboard.Current;
        KeyboardWarning = layout == KeyboardLayouts.English ? null : $"{context.Texts.KeyboardLayout}: {layout.Code.ToUpperInvariant()}";
    }

    [RelayCommand(CanExecute = nameof(CanUnlock))]
    private async Task UnlockAsync()
    {
        if (!HasPassword)
        {
            unlocked();
            return;
        }

        string password = Password;
        IsBusy = true;
        Message = context.Texts.Checking;
        try
        {
            LoginResult result = await context.RunAsync("unlock", () => context.SignIn.Unlock(session, password));
            switch (result.Status)
            {
                case LoginStatus.Success or LoginStatus.PasswordChangeRequired:
                    unlocked();
                    break;
                case LoginStatus.Locked:
                    Message = TextSet.Format(context.Texts.LockedFor, context.Texts.FormatDelay(result.LockedFor));
                    break;
                default:
                    Message = context.Texts.WrongPassword;
                    break;
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            Message = exception.Message;
        }
        finally
        {
            Password = "";
            IsBusy = false;
        }
    }

    private bool CanUnlock() => !IsBusy;
}
