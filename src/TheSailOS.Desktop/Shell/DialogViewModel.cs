using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>A question that has to be answered before anything else. It can ask an administrator for name and password.</summary>
public sealed partial class DialogViewModel(DesktopContext context, ShellSession session, string title, string text, string acceptText) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _answer = new();

    public Localizer L => context.Localizer;

    public string Title => title;

    public string Text => text;

    public string AcceptText => acceptText;

    /// <summary>What an administrator would allow, or <see langword="null"/> for a simple question.</summary>
    public string? Action { get; init; }

    public bool NeedsAccount => Action is not null;

    /// <summary>Whether it asks for a text, such as a name.</summary>
    public bool HasInput { get; init; }

    /// <summary>Whether no text is an answer too.</summary>
    public bool MayBeEmpty { get; init; }

    /// <summary>The text that has to be typed to go on, or <see langword="null"/>. For what cannot be undone.</summary>
    public string? RequiredInput { get; init; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    public partial string Input { get; set; } = "";

    /// <summary>The administrator who has allowed it, if one had to.</summary>
    public string? Approver { get; private set; }

    /// <summary>True for yes.</summary>
    public Task<bool> Answer => _answer.Task;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    public partial bool IsBusy { get; private set; }

    [RelayCommand]
    public void Cancel() => _answer.TrySetResult(false);

    [RelayCommand(CanExecute = nameof(CanAccept))]
    private async Task AcceptAsync()
    {
        if (Action is not { } action)
        {
            _answer.TrySetResult(true);
            return;
        }

        string name = Name.Trim();
        string password = Password;
        IsBusy = true;
        Message = context.Texts.Checking;
        try
        {
            LoginResult result = await context.RunAsync("approval", () => context.SignIn.Approve(session, name, password, action));
            Message = result.Status == LoginStatus.Locked
                ? TextSet.Format(context.Texts.LockedFor, context.Texts.FormatDelay(result.LockedFor))
                : context.Texts.NotAllowed;
            if (result.Status == LoginStatus.Success)
            {
                Approver = result.Account!.Name;
                _answer.TrySetResult(true);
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

    private bool CanAccept() => !IsBusy && (!HasInput || (RequiredInput is null ? MayBeEmpty || !string.IsNullOrWhiteSpace(Input) : Input.Trim() == RequiredInput));
}
