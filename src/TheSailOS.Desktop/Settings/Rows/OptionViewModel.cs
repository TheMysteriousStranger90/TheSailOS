using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Controls;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>One of the things to choose from.</summary>
/// <param name="id">For tests.</param>
/// <param name="text">Its name now.</param>
/// <param name="isSelected">Whether it is the chosen one.</param>
/// <param name="select">Chooses it.</param>
public sealed partial class OptionViewModel(string id, Func<string> text, Func<bool> isSelected, Func<Task> select) : ObservableObject
{
    public string Id => id;

    public string Text => text();

    public bool IsSelected => isSelected();

    /// <summary>A dot in the colour it stands for. It may depend on the theme.</summary>
    public IBrush? Sample => GetSample?.Invoke();

    /// <summary>A small wallpaper.</summary>
    public Backdrop? Preview => GetPreview?.Invoke();

    public Func<IBrush>? GetSample { get; init; }

    public Func<Backdrop>? GetPreview { get; init; }

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private Task SelectAsync() => select();
}
