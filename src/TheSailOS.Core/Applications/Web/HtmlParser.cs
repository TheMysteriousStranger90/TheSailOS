using System.Collections.Frozen;

namespace TheSailOS.Core.Applications.Web;

/// <summary>
/// Reads pages the way browsers do: whatever is wrong in them is guessed, nothing is an error. The rules are the
/// important ones of the standard, not all of them.
/// </summary>
public sealed class HtmlParser
{
    /// <summary>What is deeper stands next to each other instead of in each other. The layout is recursive.</summary>
    private const int MaximumDepth = HtmlNode.MaximumDepth;
    private const int MaximumOpen = 1000;
    private const int MaximumNodes = 60_000;

    private static readonly FrozenSet<string> s_void = FrozenSet.ToFrozenSet(
        ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"]);

    /// <summary>Their contents are no tags.</summary>
    private static readonly FrozenSet<string> s_raw = FrozenSet.ToFrozenSet(["script", "style", "textarea", "title", "xmp", "noembed", "noframes", "iframe"]);

    /// <summary>A paragraph ends before them.</summary>
    private static readonly FrozenSet<string> s_blocks = FrozenSet.ToFrozenSet(
    [
        "address", "article", "aside", "blockquote", "center", "details", "dialog", "dir", "div", "dl", "fieldset", "figcaption", "figure", "footer",
        "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup", "hr", "main", "menu", "nav", "ol", "p", "pre", "section", "summary", "table", "ul",
    ]);

    /// <summary>What may stand in the head of a page. Anything else begins its body.</summary>
    private static readonly FrozenSet<string> s_head = FrozenSet.ToFrozenSet(["base", "link", "meta", "noscript", "script", "style", "template", "title"]);

    /// <summary>What closes others before it opens: the names it closes, and the ones it does not look behind.</summary>
    private static readonly FrozenDictionary<string, (string[] Closes, string[] Limits)> s_implied = new Dictionary<string, (string[], string[])>
    {
        ["li"] = (["li"], ["ul", "ol", "menu", "dir"]),
        ["dt"] = (["dt", "dd"], ["dl"]),
        ["dd"] = (["dt", "dd"], ["dl"]),
        ["tr"] = (["tr", "td", "th", "caption"], ["table"]),
        ["td"] = (["td", "th"], ["tr", "table"]),
        ["th"] = (["td", "th"], ["tr", "table"]),
        ["thead"] = (["thead", "tbody", "tfoot", "tr", "td", "th", "caption"], ["table"]),
        ["tbody"] = (["thead", "tbody", "tfoot", "tr", "td", "th", "caption"], ["table"]),
        ["tfoot"] = (["thead", "tbody", "tfoot", "tr", "td", "th", "caption"], ["table"]),
        ["option"] = (["option"], ["select"]),
    }.ToFrozenDictionary();

    private readonly string _text;
    private readonly bool _keepsScripts;
    private readonly HtmlNode _root = new("html", null);
    private readonly List<HtmlNode> _open;
    private HtmlNode? _head;
    private HtmlNode? _body;
    private int _position;
    private int _nodes;

    private HtmlParser(string text, bool keepsScripts)
    {
        _text = text;
        _keepsScripts = keepsScripts;
        _open = [_root];
    }

    /// <param name="text">The page.</param>
    /// <param name="keepsScripts">Whether somebody will run them. They may be large.</param>
    /// <returns>The root of the page. Its children are the head and the body.</returns>
    public static HtmlNode Parse(string text, bool keepsScripts = false)
    {
        ArgumentNullException.ThrowIfNull(text);

        var parser = new HtmlParser(text, keepsScripts);
        parser.Run();
        parser.OpenBody(null);
        return parser._root;
    }

    /// <summary>Reads what a script puts into a page.</summary>
    /// <param name="text">A piece of a page.</param>
    /// <returns>A node of the kind <see cref="HtmlNode.FragmentName"/> with what is in it.</returns>
    internal static HtmlNode ParsePiece(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Parts of tables and lists may stand alone here, so nothing is said about what is around them.
        var parser = new HtmlParser(text, keepsScripts: true);
        parser._body = parser.Open(HtmlNode.FragmentName, null);
        parser.Run();
        HtmlNode result = parser._body;
        result.Detach();
        return result;
    }

    private void Run()
    {
        while (_position < _text.Length && _nodes < MaximumNodes)
        {
            int next = _text.IndexOf('<', _position);
            if (next < 0)
            {
                next = _text.Length;
            }

            if (next > _position)
            {
                AddText(HtmlEntities.Decode(_text[_position..next]));
                _position = next;
                continue;
            }

            char kind = next + 1 < _text.Length ? _text[next + 1] : ' ';
            if (char.IsAsciiLetter(kind))
            {
                ReadStartTag();
            }
            else if (kind == '/')
            {
                ReadEndTag();
            }
            else if (kind is '!' or '?')
            {
                SkipComment();
            }
            else
            {
                AddText("<");
                _position++;
            }
        }
    }

    private void SkipComment()
    {
        bool isComment = string.CompareOrdinal(_text, _position, "<!--", 0, 4) == 0;
        int end = isComment ? _text.IndexOf("-->", _position + 4, StringComparison.Ordinal) : _text.IndexOf('>', _position);

        // Frameworks mark with them where their parts begin and end.
        if (isComment && _keepsScripts && _body is not null)
        {
            Current.Add(new HtmlNode(HtmlNode.CommentName, null) { Text = _text[(_position + 4)..(end < 0 ? _text.Length : end)] });
            _nodes++;
        }

        _position = end < 0 ? _text.Length : end + (isComment ? 3 : 1);
    }

    private string ReadName()
    {
        int start = _position;
        while (_position < _text.Length && !char.IsWhiteSpace(_text[_position]) && _text[_position] is not ('>' or '/' or '='))
        {
            _position++;
        }

#pragma warning disable CA1308 // The names of HTML have small letters.
        return _text[start.._position].ToLowerInvariant();
#pragma warning restore CA1308
    }

    private void ReadEndTag()
    {
        _position += 2;
        string name = ReadName();
        int end = _text.IndexOf('>', _position);
        _position = end < 0 ? _text.Length : end + 1;
        if (name is "p" && !_open.Exists(static node => node.Name == "p"))
        {
            // The standard asks for an empty paragraph here, and pages rely on the space it makes.
            Open("p", null);
        }

        if (name is "html" or "body" or "head")
        {
            if (name == "head" && _open[^1] == _head)
            {
                _open.RemoveAt(_open.Count - 1);
            }

            return;
        }

        // The end of something outside of a table does not close the cell.
        bool isTablePart = name is "table" or "tr" or "td" or "th" or "tbody" or "thead" or "tfoot";
        for (int i = _open.Count - 1; i > 0; i--)
        {
            string open = _open[i].Name;
            if (open == name)
            {
                _open.RemoveRange(i, _open.Count - i);
                return;
            }

            if (open is "body" || (!isTablePart && open is "td" or "th" or "table"))
            {
                return;
            }
        }
    }

    private void ReadStartTag()
    {
        _position++;
        string name = ReadName();
        Dictionary<string, string>? attributes = ReadAttributes(out bool isClosed);
        switch (name)
        {
            case "html":
                foreach ((string attribute, string value) in attributes ?? [])
                {
                    _root.SetAttribute(attribute, _root[attribute] ?? value);
                }

                return;
            case "frameset":
                return;
            case "head":
                if (_head is null && _body is null)
                {
                    _head = Open("head", attributes);
                }

                return;
            case "body":
                OpenBody(attributes);
                return;
        }

        if (_body is null && s_head.Contains(name))
        {
            _head ??= Open("head", null);
        }
        else
        {
            OpenBody(null);
        }

        CloseImplied(name);
        HtmlNode node = Open(name, attributes);
        if (s_void.Contains(name) || (isClosed && node.FindAround("svg") is not null))
        {
            Close(node);
        }
        else if (name == "pre")
        {
            // A line break right after the tag is not a part of the text.
            _position += string.CompareOrdinal(_text, _position, "\r\n", 0, 2) == 0 ? 2 : _position < _text.Length && _text[_position] == '\n' ? 1 : 0;
        }
        else if (s_raw.Contains(name))
        {
            ReadRaw(node);
            Close(node);
        }
    }

    private Dictionary<string, string>? ReadAttributes(out bool isClosed)
    {
        Dictionary<string, string>? attributes = null;
        isClosed = false;
        while (_position < _text.Length)
        {
            char character = _text[_position];
            if (character == '>')
            {
                _position++;
                return attributes;
            }

            if (char.IsWhiteSpace(character) || character is '/' or '=')
            {
                isClosed = character == '/';
                _position++;
                continue;
            }

            isClosed = false;
            string name = ReadName();
            string value = ReadValue();
            attributes ??= [];
            attributes.TryAdd(name, value);
        }

        return attributes;
    }

    private string ReadValue()
    {
        int start = _position;
        SkipSpace();
        if (_position >= _text.Length || _text[_position] != '=')
        {
            _position = start;
            return "";
        }

        _position++;
        SkipSpace();
        if (_position >= _text.Length)
        {
            return "";
        }

        char quote = _text[_position];
        int end;
        if (quote is '"' or '\'')
        {
            start = _position + 1;
            end = _text.IndexOf(quote, start);
            end = end < 0 ? _text.Length : end;
            _position = Math.Min(end + 1, _text.Length);
        }
        else
        {
            start = _position;
            while (_position < _text.Length && !char.IsWhiteSpace(_text[_position]) && _text[_position] != '>')
            {
                _position++;
            }

            end = _position;
        }

        return HtmlEntities.Decode(_text[start..end]);
    }

    private void SkipSpace()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }
    }

    private void ReadRaw(HtmlNode node)
    {
        string mark = "</" + node.Name;
        int end = _text.IndexOf(mark, _position, StringComparison.OrdinalIgnoreCase);
        end = end < 0 ? _text.Length : end;

        if ((node.Name is "style" or "title" or "textarea" || (node.Name == "script" && _keepsScripts)) && end > _position)
        {
            string text = _text[_position..end];
            node.Add(new HtmlNode(node.Name is "style" or "script" ? text : HtmlEntities.Decode(text)));
            _nodes++;
        }

        int close = _text.IndexOf('>', Math.Min(end + mark.Length, _text.Length));
        _position = close < 0 ? _text.Length : close + 1;
    }

    private void OpenBody(Dictionary<string, string>? attributes)
    {
        if (_body is null)
        {
            _open.RemoveRange(1, _open.Count - 1);
            _body = Open("body", attributes);
        }
    }

    private void CloseImplied(string name)
    {
        if (s_blocks.Contains(name))
        {
            CloseUpTo(["p"], ["td", "th", "table", "button", "li", "div", "section", "article", "blockquote"]);
        }

        // A heading that was not closed ends with the next one.
        if (name is ['h', >= '1' and <= '6'] && _open[^1].Name is ['h', >= '1' and <= '6'])
        {
            _open.RemoveAt(_open.Count - 1);
        }

        if (s_implied.TryGetValue(name, out var rule))
        {
            CloseUpTo(rule.Closes, rule.Limits);
        }

        // Links do not stand in links.
        if (name == "a" && _open.FindLastIndex(static node => node.Name == "a") is > 0 and int link && !_open.Exists(static node => node.Name is "td" or "th"))
        {
            _open.RemoveRange(link, _open.Count - link);
        }
    }

    /// <summary>Closes the outermost of the named elements that is not behind a limit.</summary>
    private void CloseUpTo(string[] names, string[] limits)
    {
        int found = -1;
        for (int i = _open.Count - 1; i > 0 && !limits.Contains(_open[i].Name); i--)
        {
            if (names.Contains(_open[i].Name))
            {
                found = i;
            }
        }

        if (found > 0)
        {
            _open.RemoveRange(found, _open.Count - found);
        }
    }

    private HtmlNode Open(string name, Dictionary<string, string>? attributes)
    {
        var node = new HtmlNode(name, attributes);
        Current.Add(node);
        _nodes++;
        if (_open.Count < MaximumOpen)
        {
            _open.Add(node);
        }

        return node;
    }

    private HtmlNode Current => _open[Math.Min(_open.Count, MaximumDepth) - 1];

    private void Close(HtmlNode node)
    {
        if (_open[^1] == node)
        {
            _open.RemoveAt(_open.Count - 1);
        }
    }

    private void AddText(string text)
    {
        bool isSpace = string.IsNullOrWhiteSpace(text);
        if (_body is null)
        {
            if (isSpace)
            {
                return;
            }

            OpenBody(null);
        }

        // Spaces between the parts of a table mean nothing.
        if (!isSpace || Current.Name is not ("table" or "tr" or "tbody" or "thead" or "tfoot" or "ul" or "ol"))
        {
            if (_keepsScripts && Current.Children is [.., { IsText: true } before])
            {
                // Scripts expect one text and not the pieces the parser has found.
                before.Text += text;
                return;
            }

            Current.Add(new HtmlNode(text));
            _nodes++;
        }
    }
}
