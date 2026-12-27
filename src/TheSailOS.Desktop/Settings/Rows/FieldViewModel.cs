using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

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

    /// <summary>Chooses the text instead of typing it. Gives <see langword="null"/> if the user does not want any.</summary>
    public Func<Task<string?>>? Choose { get; init; }

    public bool CanChoose => Choose is not null;

    /// <summary>What the button for <see cref="Choose"/> says.</summary>
    public Func<string>? ChooseLabel { get; init; }

    public string ChooseText => ChooseLabel?.Invoke() ?? "";

    /// <summary>For tests.</summary>
    public string ChooseId => id + "-choose";

    [RelayCommand]
    private async Task ChooseTextAsync()
    {
        if (Choose is not null && await Choose() is { } text)
        {
            Text = text;
        }
    }

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    public void Refresh()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(ChooseText));
    }
}
