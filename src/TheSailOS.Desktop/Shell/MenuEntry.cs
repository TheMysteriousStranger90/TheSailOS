using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Shell;

/// <summary>An application or an action in the menu.</summary>
/// <param name="id">For tests and the log.</param>
/// <param name="icon">Its outline.</param>
/// <param name="title">Its name in the chosen language.</param>
/// <param name="description">What it does.</param>
/// <param name="keywords">Other words to find it by, such as its names in the other languages.</param>
/// <param name="run">Does it.</param>
public sealed partial class MenuEntry(string id, string icon, string title, string description, IReadOnlyList<string> keywords, Action run) : ObservableObject
{
    public string Id => id;

    public string Icon => icon;

    public string Title => title;

    public string Description => description;

    public IReadOnlyList<string> Keywords => keywords;

    /// <summary>The one that Enter starts.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private void Run() => run();
}
