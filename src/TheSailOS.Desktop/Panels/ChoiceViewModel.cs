using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Panels;

/// <summary>One of several things of which exactly one is chosen.</summary>
public sealed partial class ChoiceViewModel(string id, string text, Func<bool> isSelected, Action select) : ObservableObject
{
    public string Id => id;

    public string Text => text;

    public bool IsSelected => isSelected();

    public void Refresh() => OnPropertyChanged(nameof(IsSelected));

    [RelayCommand]
    private void Select() => select();
}
