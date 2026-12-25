using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop;

/// <summary>Everything the renderer can do on one screen, to be looked at and used by the tests.</summary>
public sealed partial class GalleryViewModel : ObservableObject
{
    private static readonly int[] s_scales = [100, 125, 150, 175, 200];

    /// <summary>Raised when the user wants to leave the screen.</summary>
    public event EventHandler? ExitRequested;

    public IReadOnlyList<string> Ports { get; } = ["Genova", "Venezia", "Napoli", "Lisbon", "Marseille"];

    public string ScaleText => $"{ScalePercent} %";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScaleText))]
    public partial int ScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial string? SelectedPort { get; set; } = "Genova";

    [ObservableProperty]
    public partial string LastChoice { get; set; } = "none";

    [ObservableProperty]
    public partial bool IsAnimated { get; set; }

    [ObservableProperty]
    public partial string? Source { get; set; }

    [ObservableProperty]
    public partial string? Target { get; set; }

    [RelayCommand]
    private void Enlarge() => ScalePercent = s_scales.FirstOrDefault(scale => scale > ScalePercent, s_scales[^1]);

    [RelayCommand]
    private void Shrink() => ScalePercent = s_scales.LastOrDefault(scale => scale < ScalePercent, s_scales[0]);

    [RelayCommand]
    private void Choose(string choice) => LastChoice = choice;

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);
}
