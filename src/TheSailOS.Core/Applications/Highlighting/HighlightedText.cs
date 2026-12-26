namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>Knows the colours of a document that is being edited. After a change only the lines below it are looked at again.</summary>
public sealed class HighlightedText
{
    private readonly TextDocument _document;
    private readonly Highlighter? _highlighter;

    /// <summary>The state before each line, as far as it is known.</summary>
    private readonly List<int> _states = [Highlighter.Start];

    /// <param name="document">The text.</param>
    /// <param name="highlighter">The language, or <see langword="null"/> for none.</param>
    public HighlightedText(TextDocument document, Highlighter? highlighter)
    {
        ArgumentNullException.ThrowIfNull(document);

        _document = document;
        _highlighter = highlighter;
        document.Changed += row => _states.RemoveRange(Math.Min(row + 1, _states.Count), Math.Max(0, _states.Count - row - 1));
    }

    public IReadOnlyList<Token> GetTokens(int row)
    {
        if (_highlighter is null)
        {
            return [];
        }

        var tokens = new List<Token>();
        while (_states.Count <= row)
        {
            _states.Add(_highlighter.Highlight(_document.Lines[_states.Count - 1], _states[^1], tokens));
            tokens.Clear();
        }

        _highlighter.Highlight(_document.Lines[row], _states[row], tokens);
        return tokens;
    }
}
