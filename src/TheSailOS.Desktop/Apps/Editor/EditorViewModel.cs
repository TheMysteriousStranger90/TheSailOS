using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications;
using TheSailOS.Core.Applications.Highlighting;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Editor;

/// <summary>One text file.</summary>
public sealed partial class EditorViewModel : ObservableObject, IFileApp, ITitled, ICloseGuard
{
    private const int MaximumSize = 4 * 1024 * 1024;

    private readonly DesktopViewModel _desktop;
    private SailPath? _path;

    public EditorViewModel(DesktopViewModel desktop)
    {
        _desktop = desktop;
        Show("", path: null);
    }

    /// <summary>Raised when the text or the cursor has changed, so that the view follows.</summary>
    public event Action? Edited;

    public Localizer L => _desktop.L;

    public TextDocument Document { get; private set; } = new("");

    public HighlightedText? Highlighted { get; private set; }

    /// <summary>What stands in the field for the path.</summary>
    [ObservableProperty]
    public partial string PathText { get; set; } = "";

    /// <summary>What happened last.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial bool IsError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenPathCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial bool IsFinding { get; private set; }

    [ObservableProperty]
    public partial string Wanted { get; set; } = "";

    [ObservableProperty]
    public partial string Replacement { get; set; } = "";

    public string WindowTitle => (_path?.Name ?? Texts.Untitled) + (Document.IsChanged ? " •" : "");

    public string StatusText => TextSet.Format(Texts.LineAndColumn, Document.Row + 1, Document.Column + 1, Document.Lines.Count);

    private AppTextSet Texts => L.Current.Apps;

    private FileService Files => _desktop.Context.Runtime.System.Files;

    public void Open(SailPath path) => _ = LoadAsync(path);

    /// <summary>The view has changed the text or moved the cursor.</summary>
    public void NoteEdit()
    {
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(StatusText));
        Edited?.Invoke();
    }

    public async Task<bool> CanCloseAsync() =>
        !Document.IsChanged || await _desktop.Root.AskAsync(Texts.CloseWithoutSaving, _path?.Value ?? Texts.Untitled, Texts.DoNotSave);

    [RelayCommand]
    public async Task CreateNewAsync()
    {
        if (await CanCloseAsync())
        {
            Show("", path: null);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task OpenPathAsync()
    {
        if (Resolve() is { } path && await CanCloseAsync())
        {
            await LoadAsync(path);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task SaveAsync()
    {
        if (Resolve() is not { } path)
        {
            return;
        }

        TextDocument document = Document;
        byte[] contents = Encoding.UTF8.GetBytes(document.Text);
        bool isOther = path != _path;
        bool isTaken = isOther && await RunAsync(() => Files.FindFreeName(_desktop.Session.Identity, path) != path) == true;
        if (isTaken && !await _desktop.Root.AskAsync(TextSet.Format(Texts.ReplaceFile, path.Name), Texts.KeptInTimeMachine, Texts.Replace))
        {
            return;
        }

        if (await RunAsync(() =>
            {
                Files.WriteAllBytes(_desktop.Session.Identity, path, contents);
                return true;
            }) == true)
        {
            // What was typed while the disk was busy is not in the file.
            if (document.Text.Length == Encoding.UTF8.GetCharCount(contents))
            {
                document.MarkSaved();
            }

            if (isOther)
            {
                _path = path;
                Highlighted = new HighlightedText(document, Highlighter.ForFile(path.Name));
            }

            Message = Texts.Saved;
            _desktop.Context.Host.Log("editor saved a file");
            NoteEdit();
        }
    }

    [RelayCommand]
    public void Undo()
    {
        Document.Undo();
        NoteEdit();
    }

    [RelayCommand]
    public void Redo()
    {
        Document.Redo();
        NoteEdit();
    }

    [RelayCommand]
    public void ToggleFind()
    {
        IsFinding = !IsFinding;
        if (IsFinding && Document is { HasSelection: true, SelectedText: var selected } && !selected.Contains('\n', StringComparison.Ordinal))
        {
            Wanted = selected;
        }
    }

    [RelayCommand]
    public void FindNext() => Find(isBackwards: false);

    [RelayCommand]
    public void FindPrevious() => Find(isBackwards: true);

    [RelayCommand]
    public void ReplaceAll()
    {
        if (Wanted.Length > 0)
        {
            int count = Document.ReplaceAll(Wanted, Replacement);
            (Message, IsError) = (TextSet.Format(Texts.ReplacedCount, count), false);
            NoteEdit();
        }
    }

    private bool IsIdle() => !IsBusy;

    private void Find(bool isBackwards)
    {
        if (Wanted.Length > 0)
        {
            bool isFound = Document.SelectNext(Wanted, isBackwards);
            (Message, IsError) = (isFound ? null : Texts.TextNotFound, !isFound);
            NoteEdit();
        }
    }

    private void Show(string text, SailPath? path)
    {
        _path = path;
        PathText = path?.Value ?? "";
        Document = new TextDocument(text);
        Highlighted = new HighlightedText(Document, path is null ? null : Highlighter.ForFile(path.Name));
        (Message, IsError) = (null, false);
        NoteEdit();
    }

    private async Task LoadAsync(SailPath path)
    {
        string? text = await RunAsync(() =>
            Files.GetEntry(_desktop.Session.Identity, path).Size > MaximumSize
                ? throw new IOException(TextSet.Format(Texts.FileTooLarge, ByteText.Format(MaximumSize)))
                : TextFiles.Decode(Files.ReadAllBytes(_desktop.Session.Identity, path)));
        if (text is not null)
        {
            Show(text, path);
        }
    }

    private SailPath? Resolve()
    {
        string text = PathText.Trim();
        try
        {
            if (text.Length > 0)
            {
                return _desktop.Session.Resolve(text);
            }

            (Message, IsError) = (Texts.NameNeeded, true);
        }
        catch (ArgumentException exception)
        {
            (Message, IsError) = (exception.Message, true);
        }

        return null;
    }

    /// <summary>Does something with the disk on another thread and shows what went wrong.</summary>
    /// <returns>The result, or the default value after an error.</returns>
    private async Task<T?> RunAsync<T>(Func<T> work)
    {
        IsBusy = true;
        (Message, IsError) = (null, false);
        try
        {
            return await _desktop.Context.RunAsync("editor", work);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            (Message, IsError) = (exception.Message, true);
            return default;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
