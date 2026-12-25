using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop;

public sealed partial class PrototypeViewModel : ObservableObject
{
    /// <summary>Raised when the user wants to leave the screen.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Raised when the user switches between the dark and the light theme.</summary>
    public event EventHandler? ThemeChanged;

    public string CounterText => $"Clicked: {Clicks}";

    public string Greeting => string.IsNullOrWhiteSpace(Name) ? "Hello!" : $"Hello, {Name.Trim()}!";

    public IReadOnlyList<string> Ports { get; } =
        ["Genova", "Venezia", "Napoli", "Lisbon", "Marseille", "Istanbul", "Hamburg", "Rotterdam", "Valencia", "Trieste"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CounterText))]
    public partial int Clicks { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Greeting))]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial double Level { get; set; } = 40;

    [ObservableProperty]
    public partial string? SelectedPort { get; set; }

    [ObservableProperty]
    public partial bool IsDark { get; set; } = true;

    [RelayCommand]
    private void Increment() => Clicks++;

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    partial void OnIsDarkChanged(bool value) => ThemeChanged?.Invoke(this, EventArgs.Empty);
}
