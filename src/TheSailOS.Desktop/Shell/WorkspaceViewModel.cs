using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>One of the virtual desktops in the corner.</summary>
public sealed partial class WorkspaceViewModel(WindowManager manager, int number, Localizer localizer) : ObservableObject
{
    public string Text => (number + 1).ToString(CultureInfo.InvariantCulture);

    public string Tip => TextSet.Format(localizer.Current.Desktop, number + 1);

    public bool IsCurrent => manager.CurrentWorkspace == number;

    public bool HasWindows => manager.Windows.Any(window => window.Workspace == number);

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsCurrent));
        OnPropertyChanged(nameof(HasWindows));
        OnPropertyChanged(nameof(Tip));
    }

    [RelayCommand]
    private void Show() => manager.SwitchWorkspace(number);
}
