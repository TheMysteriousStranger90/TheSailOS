namespace TheSailOS.Core.Applications.Web;

/// <summary>A column in which text runs from line to line.</summary>
internal sealed class PageFlow(ITextMeasurer measurer, List<PageFragment> fragments, double x, double y, double width)
{
    private readonly List<Piece> _line = [];
    private double _lineWidth;

    /// <summary>A space was read, but nothing after it yet. At the end of a line it is dropped.</summary>
    private bool _hasSpace;
    private (string Text, PageStyle Style)? _marker;

    public double X => x;

    /// <summary>The element whose contents are added now.</summary>
    public HtmlNode? Source { get; set; }

    public double Width => width;

    /// <summary>Where the next line begins.</summary>
    public double Y { get; set; } = y;

    /// <summary>The space that the block before has asked for. The larger one of two neighbours counts.</summary>
    public double PendingMargin { get; set; }

    public bool IsLineEmpty => _line.Count == 0;

    /// <summary>What stands before the first line, such as the number in a list.</summary>
    public void SetMarker(string text, PageStyle style) => _marker = (text, style);

    public void AddText(string text, PageStyle style, int link)
    {
        if (style.KeepsSpaces)
        {
            AddLines(text, style, link);
            return;
        }

        int position = 0;
        while (position < text.Length)
        {
            if (IsSpace(text[position]))
            {
                _hasSpace = true;
                position++;
                continue;
            }

            int end = position;
            while (end < text.Length && !IsSpace(text[end]))
            {
                end++;
            }

            AddWord(text[position..end], style, link);
            position = end;
        }
    }

    /// <summary>Leaves some room, for the space around an element in a line.</summary>
    public void AddSpace(double length, PageStyle style)
    {
        if (length > 0 && !IsLineEmpty)
        {
            Add(new Piece("", style, -1, length, 0, CanBreak: true));
        }
    }

    public void AddPicture(string source, string description, double pictureWidth, double pictureHeight, PageStyle style, int link)
    {
        double scale = pictureWidth > width ? width / pictureWidth : 1;
        Add(new Piece(description, style, link, pictureWidth * scale, _hasSpace && !IsLineEmpty ? SpaceOf(style) : 0, CanBreak: true)
        {
            Picture = source,
            Source = Source,
            Height = pictureHeight * scale,
        });
        _hasSpace = false;
    }

    /// <summary>A field or a button. The text in it stands on the line of the text around it.</summary>
    public void AddControl(PageControl control, string label, double controlWidth, double controlHeight, PageStyle style)
    {
        double ascent = measurer.GetAscent(style.Text);
        double drop = Math.Max(0, (controlHeight - ascent - measurer.GetDescent(style.Text)) / 2) + measurer.GetDescent(style.Text);
        Add(new Piece(label, style, -1, Math.Min(controlWidth, width), _hasSpace && !IsLineEmpty ? SpaceOf(style) : 0, CanBreak: true)
        {
            Control = control,
            Source = control.Node,
            Height = controlHeight,
            Drop = Math.Min(drop, controlHeight),
        });
        _hasSpace = false;
    }

    /// <summary>Goes to the next line, also from an empty one.</summary>
    public void Break(PageStyle style)
    {
        if (IsLineEmpty)
        {
            Settle();
            Y += Math.Round(style.Text.Size * style.LineHeight);
        }

        FinishLine();
    }

    /// <summary>Makes the space that was asked for.</summary>
    public void Settle()
    {
        Y += PendingMargin;
        PendingMargin = 0;
    }

    public void FinishLine()
    {
        _hasSpace = false;
        if (IsLineEmpty)
        {
            return;
        }

        Settle();
        double ascent = 0;
        double descent = 0;
        double height = 0;
        foreach (Piece piece in _line)
        {
            if (piece.IsBox)
            {
                ascent = Math.Max(ascent, piece.Height - piece.Drop);
                descent = Math.Max(descent, piece.Drop);
                continue;
            }

            TextStyle text = piece.Style.Text;
            ascent = Math.Max(ascent, measurer.GetAscent(text) + text.Raise);
            descent = Math.Max(descent, measurer.GetDescent(text) - text.Raise);
            height = Math.Max(height, text.Size * piece.Style.LineHeight);
        }

        height = Math.Round(Math.Max(height, ascent + descent));
        double baseline = Math.Round(((height - ascent - descent) / 2) + ascent);
        PlaceMarker(baseline);
        double left = x + (_line[0].Style.Alignment switch
        {
            PageAlignment.Center => Math.Max(0, (width - _lineWidth) / 2),
            PageAlignment.End => Math.Max(0, width - _lineWidth),
            _ => 0,
        });
        PlacePieces(left, baseline);
        Y += height;
        _line.Clear();
        _lineWidth = 0;
    }

    private static bool IsSpace(char character) => character is ' ' or '\n' or '\r' or '\t' or '\f';

    private void PlaceMarker(double baseline)
    {
        if (_marker is not { } marker)
        {
            return;
        }

        _marker = null;
        TextStyle style = marker.Style.Text;
        double ascent = measurer.GetAscent(style);
        double markerWidth = measurer.Measure(marker.Text, style);
        fragments.Add(new PageFragment
        {
            X = Math.Max(0, x - markerWidth - (style.Size * 0.5)),
            Y = Y + baseline - ascent,
            Width = markerWidth,
            Height = ascent + measurer.GetDescent(style),
            Baseline = ascent,
            Text = marker.Text,
            Style = style,
            BeginsLine = true,
        });
    }

    /// <summary>Neighbours that look the same become one fragment, which is drawn at once.</summary>
    private void PlacePieces(double left, double baseline)
    {
        bool beginsLine = true;
        for (int i = 0; i < _line.Count;)
        {
            Piece first = _line[i];
            left += first.SpaceBefore;
            if (first.IsBox || first.Text.Length == 0)
            {
                if (first.IsBox)
                {
                    fragments.Add(new PageFragment
                    {
                        X = left,
                        Y = Y + baseline - first.Height + first.Drop,
                        Width = first.Width,
                        Height = first.Height,
                        Picture = first.Picture,
                        Control = first.Control,
                        Color = first.Control is null ? 0 : first.Style.Background,
                        BorderColor = first.Style.Border.IsEmpty ? 0 : first.Style.BorderColor,
                        Style = first.Control is null ? null : first.Style.Text,
                        Source = first.Source,
                        Text = first.Text,
                        Link = first.Link,
                    });
                }

                left += first.Width;
                i++;
                continue;
            }

            var text = new global::System.Text.StringBuilder(first.Text);
            double length = first.Width;
            for (i++; i < _line.Count && _line[i] is { IsBox: false, Text.Length: > 0 } next && next.Link == first.Link && next.Source == first.Source && next.Style.Text == first.Style.Text; i++)
            {
                text.Append(next.SpaceBefore > 0 ? " " : "").Append(next.Text);
                length += next.SpaceBefore + next.Width;
            }

            // The space before a neighbour that looks different belongs to the text too, or the words would stick together when copied.
            bool hasSpaceAfter = i < _line.Count && _line[i].SpaceBefore > 0;
            double ascent = measurer.GetAscent(first.Style.Text);
            fragments.Add(new PageFragment
            {
                X = left,
                Y = Y + baseline - ascent - first.Style.Text.Raise,
                Width = length,
                Height = ascent + measurer.GetDescent(first.Style.Text),
                Baseline = ascent,
                Text = hasSpaceAfter ? text.Append(' ').ToString() : text.ToString(),
                Style = first.Style.Text,
                Link = first.Link,
                Source = first.Source,
                BeginsLine = beginsLine,
            });
            beginsLine = false;
            left += length;
        }
    }

    private void AddLines(string text, PageStyle style, int link)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                Break(style);
            }

            if (lines[i].Length > 0)
            {
                AddWord(lines[i].Replace("\t", "    ", StringComparison.Ordinal), style, link);
            }
        }
    }

    private double SpaceOf(PageStyle style) => measurer.Measure(" ", style.Text);

    private void AddWord(string word, PageStyle style, int link)
    {
        // Hints where a word may be broken cannot be drawn.
        if (word.AsSpan().ContainsAny('\u00AD', '\u200B', '\uFEFF'))
        {
            word = word.Replace("\u00AD", "", StringComparison.Ordinal).Replace("\u200B", "", StringComparison.Ordinal).Replace("\uFEFF", "", StringComparison.Ordinal);
            if (word.Length == 0)
            {
                return;
            }
        }

        word = style.IsUpperCase ? word.ToUpperInvariant() : word;
        bool hasSpace = _hasSpace && !IsLineEmpty;
        _hasSpace = false;
        double length = measurer.Measure(word, style.Text);
        if (length <= width)
        {
            Add(new Piece(word, style, link, length, hasSpace ? SpaceOf(style) : 0, hasSpace) { Source = Source });
            return;
        }

        // Longer than a line: it is broken where the line ends.
        FinishLine();
        while (word.Length > 0)
        {
            int count = CountFitting(word, style.Text);
            Add(new Piece(word[..count], style, link, measurer.Measure(word.AsSpan(0, count), style.Text), 0, CanBreak: true) { Source = Source });
            word = word[count..];
            if (word.Length > 0)
            {
                FinishLine();
            }
        }
    }

    private int CountFitting(string word, TextStyle style)
    {
        int least = 1;
        int most = word.Length;
        while (least < most)
        {
            int middle = (least + most + 1) / 2;
            if (measurer.Measure(word.AsSpan(0, middle), style) <= width)
            {
                least = middle;
            }
            else
            {
                most = middle - 1;
            }
        }

        return least < word.Length && char.IsHighSurrogate(word[least - 1]) ? least + 1 : least;
    }

    private void Add(Piece piece)
    {
        if (!IsLineEmpty && _lineWidth + piece.SpaceBefore + piece.Width > width)
        {
            // Pieces without a space between them stay together, such as a word with one bold letter.
            int start = piece.CanBreak ? _line.Count : _line.FindLastIndex(static other => other.CanBreak);
            if (start > 0)
            {
                Piece[] rest = [.. _line[start..]];
                _line.RemoveRange(start, _line.Count - start);
                FinishLine();
                foreach (Piece moved in rest.Append(piece))
                {
                    Put(moved);
                }

                return;
            }

            // The whole line is one word made of many pieces. Better to tear it apart than to run out of the window.
            FinishLine();
        }

        Put(piece);
    }

    private void Put(Piece piece)
    {
        if (IsLineEmpty)
        {
            if (piece is { Text.Length: 0, IsBox: false })
            {
                return;
            }

            piece = piece with { SpaceBefore = 0 };
        }

        _line.Add(piece);
        _lineWidth += piece.SpaceBefore + piece.Width;
    }

    /// <param name="Text">A word, or nothing for room.</param>
    /// <param name="Style">What it looks like.</param>
    /// <param name="Link">The link it belongs to, or -1.</param>
    /// <param name="Width">How wide it is.</param>
    /// <param name="SpaceBefore">The space between it and the piece before.</param>
    /// <param name="CanBreak">Whether a line may end before it.</param>
    private sealed record Piece(string Text, PageStyle Style, int Link, double Width, double SpaceBefore, bool CanBreak)
    {
        public string? Picture { get; init; }

        public PageControl? Control { get; init; }

        public HtmlNode? Source { get; init; }

        /// <summary>Whether it is no text.</summary>
        public bool IsBox => Picture is not null || Control is not null;

        public double Height { get; init; }

        /// <summary>How much of a box hangs below the line.</summary>
        public double Drop { get; init; }
    }
}
