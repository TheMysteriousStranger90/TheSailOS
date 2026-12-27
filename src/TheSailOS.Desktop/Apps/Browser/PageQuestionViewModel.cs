using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>A question over a page. It says who asks, so that nobody takes the words of a page for those of the system.</summary>
public sealed partial class PageQuestionViewModel(Localizer localizer, string title, PageQuestion question, Action<string?> answer) : ObservableObject
{
    private const int MaximumLength = 1000;

    public Localizer L => localizer;

    public string Title => title;

    public string Text { get; } = question.Text.Length > MaximumLength ? question.Text[..MaximumLength] + "…" : question.Text;

    public bool HasField => question.Kind == PageQuestionKind.Text;

    public bool HasChoice => question.Kind != PageQuestionKind.Notice;

    [ObservableProperty]
    public partial string Value { get; set; } = question.Value;

    [RelayCommand]
    public void Accept() => answer(HasField ? Value : "");

    [RelayCommand]
    public void Refuse() => answer(null);
}
