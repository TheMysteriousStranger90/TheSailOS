namespace TheSailOS.Core.Applications.Web;

/// <summary>An element of a page, or a piece of text in it.</summary>
public sealed class HtmlNode
{
    private static readonly IReadOnlyDictionary<string, string> s_noAttributes = new Dictionary<string, string>();

    private readonly IReadOnlyDictionary<string, string> _attributes;
    private readonly List<HtmlNode> _children = [];
    private readonly ulong _bits;

    /// <summary>A piece of text.</summary>
    public HtmlNode(string text)
    {
        Name = "";
        Text = text;
        _attributes = s_noAttributes;
    }

    /// <summary>An element.</summary>
    /// <param name="name">Its name in small letters.</param>
    /// <param name="attributes">Its attributes, with names in small letters.</param>
    public HtmlNode(string name, IReadOnlyDictionary<string, string>? attributes)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Text = "";
        _attributes = attributes ?? s_noAttributes;
        ClassNames = this["class"] is { } classes ? classes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) : [];
        _bits = GetBit("", name);
        if (this["id"] is { } id)
        {
            _bits |= GetBit("#", id);
        }

        foreach (string className in ClassNames)
        {
            _bits |= GetBit(".", className);
        }
    }

    /// <summary>The name of the element, or empty for a text.</summary>
    public string Name { get; }

    public string Text { get; }

    public bool IsText => Name.Length == 0;

    public HtmlNode? Parent { get; private set; }

    /// <summary>One bit for each name, class and id of all elements around it, see <see cref="GetBit"/>.</summary>
    internal ulong Surroundings { get; private set; }

    /// <summary>Its place among the children of its parent.</summary>
    public int Index { get; private set; }

    public IReadOnlyList<HtmlNode> Children => _children;

    public IReadOnlyList<string> Classes => ClassNames;

    internal string[] ClassNames { get; } = [];

    /// <summary>How it looks, once the styles of the page were applied.</summary>
    public PageStyle? Style { get; internal set; }

    /// <summary>An attribute, or <see langword="null"/>.</summary>
    public string? this[string attribute] => _attributes.GetValueOrDefault(attribute);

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
    public string InnerText => IsText ? Text : string.Concat(Descendants.Select(static node => node.Text));

    public HtmlNode? Find(string name) => Descendants.FirstOrDefault(node => node.Name == name);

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
        child.Surroundings = Surroundings | _bits;
        child.Index = _children.Count;
        _children.Add(child);
    }
}
