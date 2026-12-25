using System.Text;
using TheSailOS.Core.Applications;
using TheSailOS.Core.Shell.Editing;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Applications;

public sealed class TextEditorCommand(FileService files) : IShellCommand
{
    public string Name => "textedit";

    public IReadOnlyList<string> OtherNames => ["edit"];

    public string Summary => "Edits a text file on the whole screen";

    public string Usage => "textedit <file>";

    public bool RequiresScreen => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        SailPath path = session.Resolve(name);
        string text = "";
        try
        {
            byte[] contents = files.ReadAllBytes(session.Identity, path);
            text = contents.Contains((byte)0) ? throw new IOException("this is not a text file") : Encoding.UTF8.GetString(contents);
        }
        catch (FileNotFoundException)
        {
            // A new file. Find out now, not after an hour of typing, whether it may be created.
            files.RequireWritable(session.Identity, path);
        }

        new Editor(context, files, path, text).Run();
        return ExitCode.Success;
    }

    private sealed class Editor(CommandContext context, FileService files, SailPath path, string text)
    {
        private const string Keys = "Ctrl+S save  Ctrl+Q leave  Ctrl+F find  Ctrl+K delete line";
        private const int TabWidth = 4;

        private readonly ILineScreen _screen = context.Screen;
        private readonly TextFrame _frame = new(context.Screen);
        private readonly TextDocument _document = new(text);
        private int _firstRow;
        private int _firstColumn;
        private string _message = Keys;
        private string _searched = "";

        private int TextHeight => _frame.Height - 2;

        public void Run()
        {
            bool isLeaving = false;
            while (!isLeaving)
            {
                Draw();
                ConsoleKeyInfo key = _screen.ReadKey();
                _message = Keys;
                isLeaving = key.Modifiers.HasFlag(ConsoleModifiers.Control) && !key.Modifiers.HasFlag(ConsoleModifiers.Alt)
                    ? HandleControl(key.Key)
                    : HandleKey(key);
            }

            _screen.Clear();
        }

        /// <returns>Whether to leave the editor.</returns>
        private bool HandleControl(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.S:
                    Save();
                    break;
                case ConsoleKey.K:
                    _document.DeleteLine();
                    break;
                case ConsoleKey.F:
                    Find();
                    break;
                case ConsoleKey.Home:
                    _document.MoveTo(0, 0);
                    break;
                case ConsoleKey.End:
                    _document.MoveTo(int.MaxValue, int.MaxValue);
                    break;
                case ConsoleKey.Q:
                    return !_document.IsChanged || Ask("Leave without saving? Press Y to leave, another key to stay.");
            }

            return false;
        }

        /// <returns>Always false: plain keys do not leave the editor.</returns>
        private bool HandleKey(ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.LeftArrow:
                    _document.MoveLeft();
                    break;
                case ConsoleKey.RightArrow:
                    _document.MoveRight();
                    break;
                case ConsoleKey.UpArrow:
                    _document.MoveTo(_document.Row - 1, _document.Column);
                    break;
                case ConsoleKey.DownArrow:
                    _document.MoveTo(_document.Row + 1, _document.Column);
                    break;
                case ConsoleKey.PageUp:
                    _document.MoveTo(_document.Row - TextHeight, _document.Column);
                    break;
                case ConsoleKey.PageDown:
                    _document.MoveTo(_document.Row + TextHeight, _document.Column);
                    break;
                case ConsoleKey.Home:
                    _document.MoveTo(_document.Row, 0);
                    break;
                case ConsoleKey.End:
                    _document.MoveTo(_document.Row, int.MaxValue);
                    break;
                case ConsoleKey.Enter:
                    _document.InsertLineEnd();
                    break;
                case ConsoleKey.Backspace:
                    _document.DeleteBack();
                    break;
                case ConsoleKey.Delete:
                    _document.Delete();
                    break;
                case ConsoleKey.Tab:
                    for (int i = 0; i < TabWidth; i++)
                    {
                        _document.Insert(' ');
                    }

                    break;
                default:
                    if (!char.IsControl(key.KeyChar))
                    {
                        _document.Insert(key.KeyChar);
                    }

                    break;
            }

            return false;
        }

        private void Save()
        {
            try
            {
                files.WriteAllBytes(context.Session.Identity, path, Encoding.UTF8.GetBytes(_document.Text));
                _document.MarkSaved();
                _message = "Saved.";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _message = $"Not saved: {exception.Message}";
            }
        }

        private void Find()
        {
            string typed = "";
            while (true)
            {
                _message = $"Find: {typed}_   (Enter without text finds the last one again)";
                Draw();
                ConsoleKeyInfo key = _screen.ReadKey();
                if (key.Key == ConsoleKey.Enter)
                {
                    break;
                }

                if (key.Key == ConsoleKey.Escape)
                {
                    _message = Keys;
                    return;
                }

                typed = key.Key == ConsoleKey.Backspace ? typed[..Math.Max(0, typed.Length - 1)]
                    : char.IsControl(key.KeyChar) ? typed
                    : typed + key.KeyChar;
            }

            _searched = typed.Length > 0 ? typed : _searched;
            _message = _searched.Length == 0 ? Keys
                : _document.FindNext(_searched) ? $"Found '{_searched}'."
                : $"'{_searched}' was not found.";
        }

        private bool Ask(string question)
        {
            _message = question;
            Draw();
            return _screen.ReadKey().Key == ConsoleKey.Y;
        }

        private void Draw()
        {
            // The part of the text that is shown follows the cursor.
            _firstRow = Math.Clamp(_firstRow, Math.Max(0, _document.Row - TextHeight + 1), _document.Row);
            _firstColumn = Math.Clamp(_firstColumn, Math.Max(0, _document.Column - _frame.Width + 1), _document.Column);

            _frame.Clear();
            _frame.Put(0, 0, $"{path}{(_document.IsChanged ? " *" : "")}   line {_document.Row + 1} of {_document.Lines.Count}", ConsoleColor.Magenta);
            for (int i = 0; i < TextHeight && _firstRow + i < _document.Lines.Count; i++)
            {
                string line = _document.Lines[_firstRow + i].Replace('\t', ' ');
                _frame.Put(0, i + 1, line.Length > _firstColumn ? line[_firstColumn..] : "");
            }

            _frame.Put(0, _frame.Height - 1, _message, ConsoleColor.Cyan);
            _frame.Show();
            _screen.SetCursor(_document.Column - _firstColumn, _document.Row - _firstRow + 1);
        }
    }
}
