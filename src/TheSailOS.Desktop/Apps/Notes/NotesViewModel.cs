using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Notes;

/// <summary>Short texts. They are saved by themselves shortly after the last letter.</summary>
public sealed partial class NotesViewModel : ObservableObject, IRefreshable, ICloseGuard
{
    private const long SaveAfterMilliseconds = 800;

    private readonly DesktopViewModel _desktop;
    private readonly NoteBook _book;
    private readonly List<NoteViewModel> _all = [];

    /// <summary>One change of the disk after the other, so that an old text never overwrites a newer one.</summary>
    private Task _lastWork = Task.CompletedTask;
    private long _editedAt;
    private bool _isShowing;

    public NotesViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _book = desktop.Context.Runtime.Notes;
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    /// <summary>Those that fit to the search.</summary>
    public ObservableCollection<NoteViewModel> Notes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    public partial NoteViewModel? Selected { get; set; }

    public bool HasSelected => Selected is not null;

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Whether the text is not in the file yet.</summary>
    public bool IsUnsaved { get; private set; }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        if (IsUnsaved && Environment.TickCount64 - _editedAt >= SaveAfterMilliseconds)
        {
            _ = SaveAsync();
        }

        foreach (NoteViewModel note in Notes)
        {
            note.Refresh();
        }
    }

    public async Task<bool> CanCloseAsync()
    {
        await SaveAsync();
        return !IsUnsaved || await _desktop.Root.AskAsync(L.Current.Apps.CloseWithoutSaving, Message ?? "", L.Current.Apps.DoNotSave);
    }

    [RelayCommand]
    public async Task CreateAsync()
    {
        await SaveAsync();
        SearchText = "";
        if (await RunAsync(() => _book.Create(_desktop.Session, "")) is { } note)
        {
            var added = new NoteViewModel(note, L);
            _all.Insert(0, added);
            Filter();
            Selected = added;
        }
    }

    [RelayCommand]
    public async Task DeleteAsync()
    {
        if (Selected is not { } deleted)
        {
            return;
        }

        await SaveAsync();
        int index = Notes.IndexOf(deleted);
        if (await RunAsync(() =>
            {
                _book.Delete(_desktop.Session, deleted.Note.Path);
                return deleted.Note;
            }) is not null)
        {
            _all.Remove(deleted);
            Filter();
            Selected = Notes.Count == 0 ? null : Notes[Math.Min(index, Notes.Count - 1)];
        }
    }

    /// <summary>Writes the text to the disk now.</summary>
    public async Task SaveAsync()
    {
        if (!IsUnsaved || Selected is not { } note)
        {
            await _lastWork;
            return;
        }

        IsUnsaved = false;
        string text = Text;
        note.Note = Note.Create(note.Note.Path, text);
        if (await RunAsync(() => _book.Save(_desktop.Session, note.Note.Path, text)) is null)
        {
            // It is tried again after the next letter, and before the window closes.
            IsUnsaved = Selected == note;
            _editedAt = long.MaxValue / 2;
        }
        else
        {
            _desktop.Context.Host.Log("notes saved");
        }
    }

    partial void OnSelectedChanging(NoteViewModel? value)
    {
        if (IsUnsaved)
        {
            _ = SaveAsync();
        }
    }

    partial void OnSelectedChanged(NoteViewModel? value)
    {
        _isShowing = true;
        Text = value?.Note.Text ?? "";
        _isShowing = false;
    }

    partial void OnTextChanged(string value)
    {
        if (!_isShowing && Selected is not null)
        {
            IsUnsaved = true;
            _editedAt = Environment.TickCount64;
        }
    }

    partial void OnSearchTextChanged(string value) => Filter();

    private async Task LoadAsync()
    {
        if (await RunAsync(() => _book.Load(_desktop.Session)) is { } notes)
        {
            _all.Clear();
            _all.AddRange(notes.Select(note => new NoteViewModel(note, L)));
            Filter();
            Selected = Notes.FirstOrDefault();
            _desktop.Context.Host.Log("notes loaded");
        }
    }

    private void Filter()
    {
        string wanted = SearchText.Trim();
        NoteViewModel[] found = [.. _all.Where(note => wanted.Length == 0 || note == Selected || note.Note.Text.Contains(wanted, StringComparison.OrdinalIgnoreCase))];

        // The list keeps its selection only if the lines stay the same.
        for (int i = Notes.Count - 1; i >= 0; i--)
        {
            if (!found.Contains(Notes[i]))
            {
                Notes.RemoveAt(i);
            }
        }

        for (int i = 0; i < found.Length; i++)
        {
            if (i >= Notes.Count || Notes[i] != found[i])
            {
                Notes.Insert(i, found[i]);
            }
        }
    }

    private async Task<T?> RunAsync<T>(Func<T> work)
        where T : class
    {
        Task before = _lastWork;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _lastWork = done.Task;
        await before;
        try
        {
            T result = await _desktop.Context.RunAsync("notes", work);
            Message = null;
            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message = TextSet.Format(L.Current.Apps.NotSavedYet, exception.Message);
            return null;
        }
        finally
        {
            done.SetResult();
        }
    }
}
