using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>All applications and actions with a search over them.</summary>
public sealed partial class MenuViewModel : ObservableObject
{
    private readonly IReadOnlyList<MenuEntry> _applications;
    private readonly IReadOnlyList<MenuEntry> _all;
    private readonly Localizer _localizer;

    /// <param name="applications">Shown while nothing is typed.</param>
    /// <param name="actions">Found by the search only; the most important ones have their own buttons.</param>
    /// <param name="localizer">The texts.</param>
    public MenuViewModel(IReadOnlyList<MenuEntry> applications, IReadOnlyList<MenuEntry> actions, Localizer localizer)
    {
        _applications = applications;
        _all = [.. applications, .. actions];
        _localizer = localizer;
        Results = applications;
        Select(0);
    }

    public Localizer L => _localizer;

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<MenuEntry> Results { get; private set; }

    public bool IsEmpty => Results.Count == 0;

    public MenuEntry? Selected => Results.FirstOrDefault(entry => entry.IsSelected);

    /// <summary>The arrow keys.</summary>
    public void Move(int step)
    {
        if (Results.Count > 0)
        {
            int index = Results.Index().FirstOrDefault(pair => pair.Item.IsSelected).Index;
            Select((index + step + Results.Count) % Results.Count);
        }
    }

    [RelayCommand]
    private void RunSelected() => Selected?.RunCommand.Execute(null);

    partial void OnQueryChanged(string value)
    {
        Results = string.IsNullOrWhiteSpace(value) ? _applications : MenuSearch.Find(_all, value);
        Select(0);
    }

    private void Select(int index)
    {
        foreach (MenuEntry entry in _all)
        {
            entry.IsSelected = false;
        }

        if (index < Results.Count)
        {
            Results[index].IsSelected = true;
        }
    }
}
