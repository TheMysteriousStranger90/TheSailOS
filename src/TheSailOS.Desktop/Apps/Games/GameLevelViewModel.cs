using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>A level of difficulty to choose.</summary>
/// <param name="owner">The game.</param>
/// <param name="number">Its place among the levels of the game.</param>
/// <param name="name">Its place in <c>AppTextSet.Difficulties</c>.</param>
public sealed partial class GameLevelViewModel(GameViewModel owner, int number, int name) : ObservableObject
{
    public string Title => owner.L.Current.Apps.Difficulties[name];

    /// <summary>For tests.</summary>
    public string Id => $"level-{number}";

    public bool IsSelected => owner.Level == number;

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Select() => owner.ChooseLevel(number);
}
