using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>One tab with what belongs to it.</summary>
/// <param name="owner">The application.</param>
/// <param name="content">What the tab shows.</param>
/// <param name="title">Its name now.</param>
public sealed partial class TabHeader(TabbedViewModel owner, object content, Func<string> title) : ObservableObject
{
    public object Content => content;

    public string Title => title();

    public bool IsSelected => owner.Selected == this;

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsSelected));
    }

    [RelayCommand]
    private void Select() => owner.Select(this);

    [RelayCommand]
    private Task CloseAsync() => owner.CloseAsync(this);
}
