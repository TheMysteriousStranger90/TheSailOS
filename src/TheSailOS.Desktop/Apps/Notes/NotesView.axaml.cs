using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Notes;

public sealed partial class NotesView : UserControl
{
    private NotesViewModel? _notes;

    public NotesView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_notes is not null)
        {
            _notes.PropertyChanged -= OnNotesChanged;
        }

        _notes = DataContext as NotesViewModel;
        if (_notes is not null)
        {
            _notes.PropertyChanged += OnNotesChanged;
        }
    }

    /// <summary>Whoever makes a new note wants to write at once.</summary>
    private void OnNotesChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(NotesViewModel.Selected) && _notes?.Selected?.Note.Text.Length == 0 && !NoteList.IsKeyboardFocusWithin)
        {
            Dispatcher.UIThread.Post(() => NoteBox.Focus(), DispatcherPriority.Input);
        }
    }
}
