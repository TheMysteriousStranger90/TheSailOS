using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

public sealed partial class AppearancePanelViewModel : PanelViewModel
{
    private static readonly int[] s_scales = [100, 125, 150, 175, 200];
    private readonly DesktopViewModel _desktop;

    public AppearancePanelViewModel(DesktopContext context, DesktopViewModel desktop)
        : base(context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        Night = new ChoiceViewModel("night", context.Texts.Night, () => desktop.Preferences.Theme == DesktopTheme.Night, () => Use(DesktopTheme.Night));
        Day = new ChoiceViewModel("day", context.Texts.Day, () => desktop.Preferences.Theme == DesktopTheme.Day, () => Use(DesktopTheme.Day));
    }

    public override string Id => "appearance";

    public ChoiceViewModel Night { get; }

    public ChoiceViewModel Day { get; }

    public string ScaleText => $"{_desktop.Preferences.Scale} %";

    private void Use(DesktopTheme theme)
    {
        _desktop.Change(_desktop.Preferences with { Theme = theme });
        Night.Refresh();
        Day.Refresh();
    }

    [RelayCommand]
    private void ShowSettings() => _desktop.ShowSettings("appearance");

    [RelayCommand]
    private void Enlarge() => SetScale(s_scales.FirstOrDefault(scale => scale > _desktop.Preferences.Scale, s_scales[^1]));

    [RelayCommand]
    private void Shrink() => SetScale(s_scales.LastOrDefault(scale => scale < _desktop.Preferences.Scale, s_scales[0]));

    private void SetScale(int scale)
    {
        _desktop.Change(_desktop.Preferences with { Scale = scale });
        OnPropertyChanged(nameof(ScaleText));
    }
}
