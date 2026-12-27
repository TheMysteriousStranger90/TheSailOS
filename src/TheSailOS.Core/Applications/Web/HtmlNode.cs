namespace TheSailOS.Core.Applications.Web;

/// <summary>
/// An element of a page, or a piece of text in it. Scripts change the tree, always under the lock of its page
/// (<see cref="WebPage.SyncRoot"/>), because the layout reads it on another thread.
/// </summary>
public sealed class HtmlNode
{
    /// <summary>A note in the page that nobody sees. Scripts mark places with them.</summary>
    internal const string CommentName = "#comment";

    /// <summary>Several nodes that are put into a page at once.</summary>
    internal const string FragmentName = "#fragment";

    /// <summary>What is around the page for its scripts. The layout never sees it.</summary>
    internal const string DocumentName = "#document";

    /// <summary>The layout is recursive, and a stack has an end. What a page has deeper is laid next to each other.</summary>
    internal const int MaximumDepth = 120;

    private readonly List<HtmlNode> _children = [];
    private Dictionary<string, string>? _attributes;

    /// <summary>A piece of text.</summary>
    public HtmlNode(string text)
    {
        Name = "";
        Text = text;
    }

    /// <summary>An element.</summary>
    /// <param name="name">Its name in small letters.</param>
    /// <param name="attributes">Its attributes, with names in small letters.</param>
    public HtmlNode(string name, IReadOnlyDictionary<string, string>? attributes)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Text = "";
        _attributes = attributes as Dictionary<string, string> ?? (attributes is null ? null : new Dictionary<string, string>(attributes));
        ReadNames();
    }

    /// <summary>The name of the element, or empty for a text.</summary>
    public string Name { get; }

    /// <summary>The text, or what a note says.</summary>
    public string Text { get; internal set; }

    public bool IsText => Name.Length == 0;

    public bool IsElement => Name.Length > 0 && Name[0] != '#';

    public HtmlNode? Parent { get; private set; }

    /// <summary>One bit for each name, class and id of all elements around it, see <see cref="GetBit"/>. Right after <see cref="RefreshSurroundings"/>.</summary>
    internal ulong Surroundings { get; set; }

    /// <summary>The same for the element itself.</summary>
    internal ulong Bits { get; private set; }

    /// <summary>Its place among the children of its parent.</summary>
    public int Index { get; private set; }

    public IReadOnlyList<HtmlNode> Children => _children;

    public IReadOnlyList<string> Classes => ClassNames;

    internal string[] ClassNames { get; private set; } = [];

    /// <summary>How it looks, once the styles of the page were applied.</summary>
    public PageStyle? Style { get; internal set; }

    /// <summary>What stands in a field of a form now, or <see langword="null"/> if nobody has changed it.</summary>
    public string? Value { get; set; }

    /// <summary>Whether a box is checked or an option chosen, or <see langword="null"/> if nobody has changed it.</summary>
    public bool? IsChosen { get; set; }

    /// <summary>Goes up when a script changes <see cref="Value"/>, so that what somebody types meanwhile is not lost.</summary>
    internal int ValueStamp { get; set; }

    /// <summary>Whether a script has run. Each one runs only once, wherever it is moved.</summary>
    internal bool HasRun { get; set; }

    /// <summary>What the scripts of the page know it as, or <see langword="null"/>.</summary>
    internal object? Handle { get; set; }

    /// <summary>What a template keeps, apart from the page, once a script has asked for it.</summary>
    internal HtmlNode? TemplateContent { get; set; }

    /// <summary>The names of the attributes, in the order of the page.</summary>
    public IEnumerable<string> AttributeNames => _attributes?.Keys ?? Enumerable.Empty<string>();

    /// <summary>An attribute, or <see langword="null"/>.</summary>
    public string? this[string attribute] => _attributes?.GetValueOrDefault(attribute);

    /// <summary>All elements and texts in it, in the order of the page, without itself.</summary>
    public IEnumerable<HtmlNode> Descendants
    {
        get
        {
            // Not recursive, so that a deep page does not need a deep stack.
            var waiting = new Stack<HtmlNode>(_children.AsEnumerable().Reverse());
            while (waiting.TryPop(out HtmlNode? node))
            {
                yield return node;
                for (int i = node._children.Count - 1; i >= 0; i--)
                {
                    waiting.Push(node._children[i]);
                }
            }
        }
    }

    /// <summary>All text in it.</summary>
    public string InnerText => IsText ? Text : string.Concat(Descendants.Where(static node => node.IsText).Select(static node => node.Text));

    public HtmlNode? Find(string name) => Descendants.FirstOrDefault(node => node.Name == name);

    /// <summary>The nearest element around it with one of the names, or itself.</summary>
    internal HtmlNode? FindAround(params ReadOnlySpan<string> names)
    {
        HtmlNode? node = this;
        while (node is not null && !names.Contains(node.Name))
        {
            node = node.Parent;
        }

        return node;
    }

    /// <summary>One of 64 bits for a name. If it is not set, the name is certainly not there; otherwise it has to be looked for.</summary>
    /// <param name="kind">Nothing for an element, <c>.</c> for a class, <c>#</c> for an id.</param>
    /// <param name="name">The name.</param>
    internal static ulong GetBit(string kind, string name)
    {
        uint hash = kind.Length == 0 ? 2166136261 : kind[0] * 16777619u;
        foreach (char character in name)
        {
            hash = (hash ^ character) * 16777619;
        }

        return 1UL << (int)((hash ^ (hash >> 15)) & 63);
    }

    internal void Add(HtmlNode child)
    {
        child.Parent = this;
        child.Surroundings = Surroundings | Bits;
        child.Index = _children.Count;
        _children.Add(child);
    }

    /// <param name="child">Belongs to nobody.</param>
    /// <param name="index">Its new place.</param>
    internal void Insert(HtmlNode child, int index)
    {
        child.Parent = this;
        _children.Insert(index, child);
        NumberFrom(index);
    }

    /// <summary>Takes it out of the page.</summary>
    internal void Detach()
    {
        if (Parent is { } parent)
        {
            parent._children.RemoveAt(Index);
            parent.NumberFrom(Index);
            Parent = null;
            Index = 0;
        }
    }

    internal void Clear()
    {
        foreach (HtmlNode child in _children)
        {
            child.Parent = null;
            child.Index = 0;
        }

        _children.Clear();
    }

    /// <param name="name">In small letters.</param>
    /// <param name="value">The new value, or <see langword="null"/> to remove it.</param>
    internal void SetAttribute(string name, string? value)
    {
        if (value is null)
        {
            _attributes?.Remove(name);
        }
        else
        {
            _attributes ??= [];
            _attributes[name] = value;
        }

        if (name is "class" or "id")
        {
            ReadNames();
        }
    }

    /// <summary>How many levels are below it.</summary>
    internal int GetHeight()
    {
        int height = 0;
        var waiting = new Stack<(HtmlNode Node, int Level)>();
        waiting.Push((this, 0));
        while (waiting.TryPop(out var next))
        {
            height = Math.Max(height, next.Level);
            foreach (HtmlNode child in next.Node._children)
            {
                waiting.Push((child, next.Level + 1));
            }
        }

        return height;
    }

    internal int GetDepth()
    {
        int depth = 0;
        for (HtmlNode? above = Parent; above is not null; above = above.Parent)
        {
            depth++;
        }

        return depth;
    }

    internal bool Contains(HtmlNode? other)
    {
        while (other is not null && other != this)
        {
            other = other.Parent;
        }

        return other is not null;
    }

    /// <summary>A copy without a parent.</summary>
    internal HtmlNode Copy(bool isDeep)
    {
        HtmlNode result = CopyOne(this);
        var waiting = new Stack<(HtmlNode From, HtmlNode To)>();
        if (isDeep)
        {
            waiting.Push((this, result));
        }

        while (waiting.TryPop(out var next))
        {
            foreach (HtmlNode child in next.From._children)
            {
                HtmlNode copy = CopyOne(child);
                next.To.Add(copy);
                waiting.Push((child, copy));
            }
        }

        return result;

        static HtmlNode CopyOne(HtmlNode node) => node.IsText ? new HtmlNode(node.Text) : new HtmlNode(node.Name, node._attributes is null ? null : new Dictionary<string, string>(node._attributes))
        {
            Text = node.Text,
            Value = node.Value,
            IsChosen = node.IsChosen,
            TemplateContent = node.TemplateContent?.Copy(isDeep: true),
        };
    }

    /// <summary>Has to be called for the root after a change, before a <see cref="CssSelector"/> is used.</summary>
    internal void RefreshSurroundings()
    {
        var waiting = new Stack<HtmlNode>();
        waiting.Push(this);
        while (waiting.TryPop(out HtmlNode? node))
        {
            foreach (HtmlNode child in node._children)
            {
                child.Surroundings = node.Surroundings | node.Bits;
                waiting.Push(child);
            }
        }
    }

    private void NumberFrom(int index)
    {
        for (int i = index; i < _children.Count; i++)
        {
            _children[i].Index = i;
        }
    }

    private void ReadNames()
    {
        ClassNames = this["class"] is { } classes ? classes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) : [];
        Bits = GetBit("", Name);
        if (this["id"] is { } id)
        {
            Bits |= GetBit("#", id);
        }

        foreach (string className in ClassNames)
        {
            Bits |= GetBit(".", className);
        }
    }
}
