using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps.Paint;

/// <summary>A colour to choose.</summary>
public sealed partial class SwatchViewModel(PaintViewModel owner, uint color) : ObservableObject
{
    /// <summary>For tests.</summary>
    public string Id => $"color-{color:X6}";

    public IBrush Brush { get; } = new SolidColorBrush(Color.FromUInt32(0xFF000000 | color)).ToImmutable();

    public bool IsSelected => (uint)owner.Color == (0xFF000000 | color);

    public void Refresh() => OnPropertyChanged(nameof(IsSelected));

    [RelayCommand]
    private void Select() => owner.Color = unchecked((int)(0xFF000000 | color));
}
