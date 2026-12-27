using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>
/// The first screen of a system without a disk of its own: it gives it one, or goes on without. Nothing is erased before the
/// name of the disk was typed, as with the command <c>setupdisk</c>.
/// </summary>
public sealed partial class SetupViewModel : ObservableObject
{
    private readonly DesktopContext _context;
    private readonly Action _goOn;
    private readonly Func<Task> _restart;
    private int _done;

    /// <param name="context">The services.</param>
    /// <param name="disks">The disks to choose from.</param>
    /// <param name="goOn">Starts the live system.</param>
    /// <param name="restart">Starts the computer again, so that it uses the disk.</param>
    public SetupViewModel(DesktopContext context, IReadOnlyList<DiskInfo> disks, Action goOn, Func<Task> restart)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _goOn = goOn;
        _restart = restart;
        Disks = [.. disks.Select(disk => new SetupDiskViewModel(disk, L, Select))];
        if (Disks is [var only])
        {
            Select(only);
        }
    }

    public Localizer L => _context.Localizer;

    public IReadOnlyList<SetupDiskViewModel> Disks { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected), nameof(Warning), nameof(TypeHint))]
    [NotifyCanExecuteChangedFor(nameof(SetUpCommand))]
    public partial SetupDiskViewModel? Selected { get; private set; }

    /// <summary>The name of the disk, typed by the user.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetUpCommand))]
    public partial string Typed { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText))]
    [NotifyCanExecuteChangedFor(nameof(SetUpCommand), nameof(GoOnCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>The disk is ready; only a restart is missing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Hint))]
    public partial bool IsDone { get; private set; }

    /// <summary>The computer starts from the disk now, and not only its files are there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial bool IsBootable { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public bool HasSelected => Selected is not null;

    public string Title => IsDone ? _context.Texts.SetupDoneTitle : _context.Texts.Welcome;

    public string Hint => !IsDone ? _context.Texts.SetupHint : IsBootable ? _context.Texts.SetupDoneBoots : _context.Texts.SetupDone;

    public string? Warning => Selected is { } disk ? TextSet.Format(_context.Texts.SetupWarning, disk.Name) : null;

    public string? TypeHint => Selected is { } disk ? TextSet.Format(_context.Texts.SetupType, disk.Name) : null;

    public string ButtonText => IsBusy ? $"{_context.Texts.SetupWorking} {Volatile.Read(ref _done)} %" : _context.Texts.SetupErase;

    /// <summary>Called twice a second: the work reports from another thread.</summary>
    public void Refresh()
    {
        if (IsBusy)
        {
            OnPropertyChanged(nameof(ButtonText));
        }
    }

    /// <summary>The language of this screen only; users choose their own.</summary>
    [RelayCommand]
    private void ChooseLanguage(InterfaceLanguage language)
    {
        _context.Localizer.Language = language;
        OnPropertyChanged(string.Empty);
        foreach (SetupDiskViewModel disk in Disks)
        {
            disk.Refresh();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSetUp))]
    private async Task SetUpAsync()
    {
        string name = Selected!.Name;
        IsBusy = true;
        Message = null;
        try
        {
            Volatile.Write(ref _done, 0);
            IsBootable = await _context.RunAsync(
                "disks", () => _context.Runtime.SetUpDisk(DefaultAccount.Name, name, percent => Volatile.Write(ref _done, percent)));
            IsDone = true;
            _context.Host.Log(IsBootable ? "setup prepared a disk to start from" : "setup prepared a disk");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Message = exception.Message;
            _context.Host.Log("setup failed");
        }
        finally
        {
            Typed = "";
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoOn))]
    private void GoOn() => _goOn();

    [RelayCommand]
    private Task RestartAsync() => _restart();

    private bool CanSetUp() => !IsBusy && !IsDone && Selected is { } disk && Typed.Trim() == disk.Name;

    private bool CanGoOn() => !IsBusy;

    private void Select(SetupDiskViewModel disk)
    {
        if (IsBusy)
        {
            return;
        }

        Selected = disk;
        Typed = "";
        foreach (SetupDiskViewModel other in Disks)
        {
            other.IsSelected = other == disk;
        }
    }
}
