using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Settings.Rows;

/// <param name="id">For tests.</param>
/// <param name="text">What it says.</param>
/// <param name="run">What it does.</param>
public sealed partial class RowButton(string id, Func<string> text, Func<Task> run) : ObservableObject
{
    public string Id => id;

    public string Text => text();

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private Task RunAsync() => run();
}
