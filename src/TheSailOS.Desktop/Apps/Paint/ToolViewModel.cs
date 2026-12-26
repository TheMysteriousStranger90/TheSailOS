using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Drawing;

namespace TheSailOS.Desktop.Apps.Paint;

/// <summary>A button of the tool box.</summary>
public sealed partial class ToolViewModel(PaintViewModel owner, DrawingTool tool, string icon) : ObservableObject
{
    /// <summary>For tests.</summary>
    public string Id => $"tool-{tool}";

    public string Icon => icon;

    public string Title => owner.L.Current.Apps.ToolNames[(int)tool];

    public bool IsSelected => owner.Tool == tool;

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Select() => owner.Tool = tool;
}
