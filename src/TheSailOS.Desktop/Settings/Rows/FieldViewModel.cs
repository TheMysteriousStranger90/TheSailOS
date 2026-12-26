using CommunityToolkit.Mvvm.ComponentModel;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>A field of a form.</summary>
/// <param name="id">For tests.</param>
/// <param name="label">What belongs into it.</param>
public sealed partial class FieldViewModel(string id, Func<string> label) : ObservableObject
{
    public string Id => id;

    public string Label => label();

    public bool IsSecret { get; init; }

    /// <summary>What stands for a typed letter.</summary>
    public char PasswordChar => IsSecret ? '•' : '\0';

    /// <summary>Whether the text stays after the button has worked.</summary>
    public bool IsKept { get; init; }

    public int Width { get; init; } = 200;

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    public void Refresh() => OnPropertyChanged(nameof(Label));
}
