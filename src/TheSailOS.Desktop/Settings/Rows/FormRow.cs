using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Fields that belong together, and a button that uses them.</summary>
/// <param name="text">What it is for.</param>
/// <param name="button">What the button says, or <see langword="null"/> if there is none.</param>
/// <param name="submit">Uses the texts of the fields. Returns what is wrong, or <see langword="null"/>.</param>
/// <param name="fields">The fields.</param>
public sealed partial class FormRow(
    Func<TextSet, SettingText> text, Func<string>? button, Func<IReadOnlyList<string>, Task<string?>>? submit, params IReadOnlyList<FieldViewModel> fields)
    : SettingRow(text)
{
    /// <summary>For tests.</summary>
    public string ButtonId => fields[0].Id + "-ok";

    public IReadOnlyList<FieldViewModel> Fields => fields;

    public string ButtonText => button?.Invoke() ?? "";

    public bool HasButton => button is not null;

    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Whether the message is good news.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsBusy { get; private set; }

    public override void Refresh()
    {
        OnPropertyChanged(string.Empty);
        foreach (FieldViewModel field in fields)
        {
            field.Refresh();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        if (submit is null || !IsEnabled)
        {
            return;
        }

        IsBusy = true;
        IsDone = false;
        Message = null;
        string? problem = await submit([.. fields.Select(field => field.IsSecret ? field.Text : field.Text.Trim())]);
        IsBusy = false;
        IsDone = problem is null;
        Message = problem ?? Section.Context.Texts.Settings.Done;
        foreach (FieldViewModel field in fields.Where(field => field.IsSecret || (IsDone && !field.IsKept)))
        {
            field.Text = "";
        }
    }

    private bool CanSubmit() => !IsBusy;
}
