using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps;

/// <summary>Everything the renderer can do in one window, to be looked at and used by the tests.</summary>
/// <param name="log">Reports what happened; typed text is only compared.</param>
public sealed partial class GalleryViewModel(Action<string> log) : ObservableObject
{
    public IReadOnlyList<string> Ports { get; } = ["Genova", "Venezia", "Napoli", "Lisbon", "Marseille"];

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
    private void Choose(string choice) => LastChoice = choice;

    partial void OnSelectedPortChanged(string? value) => log($"gallery port={value}");

    partial void OnLastChoiceChanged(string value) => log($"gallery choice={value}");

    partial void OnTargetChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            log($"gallery pasted {value.Length} letters, same={value == Source}");
        }
    }
}
