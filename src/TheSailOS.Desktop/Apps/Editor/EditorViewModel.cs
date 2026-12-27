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
public sealed partial class EditorViewModel : DocumentViewModel
{
    private const int MaximumSize = 4 * 1024 * 1024;

    public EditorViewModel(DesktopViewModel desktop)
        : base(desktop, "editor", MaximumSize) => Show("", path: null);

    /// <summary>Raised when the text or the cursor has changed, so that the view follows.</summary>
    public event Action? Edited;

    public TextDocument Document { get; private set; } = new("");

    public HighlightedText? Highlighted { get; private set; }

    [ObservableProperty]
    public partial bool IsFinding { get; private set; }

    [ObservableProperty]
    public partial string Wanted { get; set; } = "";

    [ObservableProperty]
    public partial string Replacement { get; set; } = "";

    public string StatusText => TextSet.Format(Texts.LineAndColumn, Document.Row + 1, Document.Column + 1, Document.Lines.Count);

    protected override bool IsChanged => Document.IsChanged;

    /// <summary>The view has changed the text or moved the cursor.</summary>
    public void NoteEdit()
    {
        NoteChange();
        OnPropertyChanged(nameof(StatusText));
        Edited?.Invoke();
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

    protected override bool IsWanted(FileEntry entry) => FileKinds.Get(entry) is FileKind.Text or FileKind.Script or FileKind.Other;

    protected override void ShowNew() => Show("", path: null);

    protected override Action Read(SailPath path, byte[] contents)
    {
        string text = TextFiles.Decode(contents);
        return () => Show(text, path);
    }

    protected override (Func<byte[]> Write, Action MarkSaved) PrepareSave()
    {
        TextDocument document = Document;
        string text = document.Text;
        return (() => Encoding.UTF8.GetBytes(text), () =>
        {
            // What was typed while the disk was busy is not in the file.
            if (document.Text.Length == text.Length)
            {
                document.MarkSaved();
            }
        });
    }

    protected override void OnRenamed(SailPath path)
    {
        Highlighted = new HighlightedText(Document, Highlighter.ForFile(path.Name));
        Edited?.Invoke();
    }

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
        Document = new TextDocument(text);
        Highlighted = new HighlightedText(Document, path is null ? null : Highlighter.ForFile(path.Name));
        NoteEdit();
    }
}
