using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Planning;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Notes;

/// <summary>A note in the list.</summary>
public sealed partial class NoteViewModel(Note note, Localizer localizer) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial Note Note { get; set; } = note;

    /// <summary>For tests.</summary>
    public string Id => Note.Path.Name;

    public string Title => Note.Title.Length > 0 ? Note.Title : localizer.Current.Apps.EmptyNote;

    public string Preview => Note.Preview;

    public void Refresh() => OnPropertyChanged(nameof(Title));
}
