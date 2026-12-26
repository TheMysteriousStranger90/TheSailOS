using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>A page that was loaded, with its style sheets.</summary>
public sealed class WebPage
{
    /// <summary>The text for reading should not run over a whole wide window.</summary>
    private const double ReaderWidth = 760;

    private readonly HtmlNode _root;
    private readonly HtmlNode _body;
    private readonly List<string> _sheets = [];
    private HtmlNode? _article;

    private WebPage(Uri address, HtmlNode root)
    {
        _root = root;
        _body = root.Children.LastOrDefault(static node => node.Name == "body") ?? root;
        Address = address;
        BaseAddress = root.Find("base")?["href"] is { } link && Uri.TryCreate(address, link, out Uri? other) ? other : address;
        Title = string.Join(' ', (root.Find("title")?.InnerText ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Where the page came from.</summary>
    public Uri Address { get; }

    /// <summary>What its links are relative to.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Its title, or empty.</summary>
    public string Title { get; }

    /// <summary>The colour of the paper.</summary>
    public uint Paper { get; private set; } = CssColor.White;

    public static WebPage Parse(Uri address, string text) => new(address, HtmlParser.Parse(text));

    /// <summary>A page with a plain text in it.</summary>
    public static WebPage FromText(Uri address, string text)
    {
        var root = new HtmlNode("html", null);
        var body = new HtmlNode("body", null);
        var lines = new HtmlNode("pre", null);
        lines.Add(new HtmlNode(text));
        body.Add(lines);
        root.Add(body);
        return new WebPage(address, root);
    }

    /// <summary>A page that shows one picture.</summary>
    public static WebPage FromPicture(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var root = new HtmlNode("html", null);
        var body = new HtmlNode("body", null);
        body.Add(new HtmlNode("img", new Dictionary<string, string> { ["src"] = address.AbsoluteUri }));
        root.Add(body);
        return new WebPage(address, root);
    }

    /// <summary>The style sheets the page wants to have, in their order. Those for printers are left out.</summary>
    public IReadOnlyList<string> SheetLinks =>
    [
        .. _root.Descendants
            .Where(static node => node.Name == "link"
                && node["rel"]?.Contains("stylesheet", StringComparison.OrdinalIgnoreCase) == true
                && node["rel"]?.Contains("alternate", StringComparison.OrdinalIgnoreCase) != true
                && node["href"] is not null
                && node["media"] is null or "" or "all" or "screen")
            .Select(static node => node["href"]!),
    ];

    /// <summary>The pictures that can be seen, each one once.</summary>
    public IReadOnlyList<string> Pictures =>
        [.. _root.Descendants.Where(static node => node.Name == "img").Select(LayoutEngine.GetPictureSource).OfType<string>().Distinct()];

    /// <summary>Where a page without JavaScript sends its readers at once, or <see langword="null"/>.</summary>
    public string? Forward
    {
        get
        {
            const double Soon = 5;
            string? content = _root.Descendants.FirstOrDefault(static node =>
                node.Name == "meta" && string.Equals(node["http-equiv"], "refresh", StringComparison.OrdinalIgnoreCase))?["content"];
            string[] parts = content?.Split([';', ','], 2) ?? [];
            return parts is [var delay, var target]
                && double.TryParse(delay, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && seconds <= Soon
                && target.IndexOf("url=", StringComparison.OrdinalIgnoreCase) is >= 0 and var start
                ? target[(start + 4)..].Trim(' ', '\'', '"')
                : null;
        }
    }

    /// <summary>Whether there is a text on it that is worth reading without everything around it.</summary>
    public bool HasArticle => FindArticle() is not null;

    public void AddSheet(string text) => _sheets.Add(text);

    /// <summary>Makes a layout. Takes a while; not for a thread that draws, and not from two threads at once.</summary>
    /// <param name="measurer">Knows the fonts.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="getPictureSize">The size of a picture, or <see langword="null"/> while it is not here.</param>
    /// <param name="reader">The colours for reading only the text, or <see langword="null"/> for the page as it wants to be.</param>
    public PageLayout Lay(ITextMeasurer measurer, double width, Func<string, (int Width, int Height)?> getPictureSize, ReaderColors? reader = null)
    {
        ArgumentNullException.ThrowIfNull(measurer);
        ArgumentNullException.ThrowIfNull(getPictureSize);

        double space = Math.Max(200, width);
        var sheet = new StyleSheet(space);
        sheet.AddDefaults(StyleResolver.Defaults);
        HtmlNode shown = _root;
        if (reader is not null)
        {
            shown = FindArticle() ?? _body;
            double side = Math.Max(16, (space - ReaderWidth) / 2);
            sheet.AddDefaults(string.Create(CultureInfo.InvariantCulture, $$"""
                {{shown.Name}} { padding: 24px {{side}}px 48px; margin: 0; font-size: 18px; line-height: 1.6; max-width: none }
                nav, aside, form, footer, noscript { display: none }
                a[href] { color: #{{reader.Link & 0xFFFFFF:x6}} }
                """));
        }
        else
        {
            foreach (string text in ReadOwnSheets())
            {
                sheet.Add(text);
            }
        }

        new StyleResolver(sheet, space).Resolve(shown, reader?.Text ?? CssColor.Black);
        Paper = reader?.Paper ?? FindPaper();
        return new LayoutEngine(measurer, getPictureSize).Run(shown, space);
    }

    /// <summary>The sheets in the page itself come after those it has loaded.</summary>
    private IEnumerable<string> ReadOwnSheets() =>
        _sheets.Concat(_root.Descendants.Where(static node => node.Name == "style" && node["media"] is null or "" or "all" or "screen").Select(static node => node.InnerText));

    private uint FindPaper()
    {
        uint paper = CssColor.White;
        foreach (HtmlNode node in new[] { _root, _body })
        {
            if (node.Style is { Background: var color } && color >> 24 > 0)
            {
                paper = CssColor.Over(color, paper);
            }
        }

        return paper;
    }

    /// <summary>The element with the most text in its paragraphs.</summary>
    private HtmlNode? FindArticle()
    {
        const int EnoughLetters = 500;
        if (_article is not null)
        {
            return _article;
        }

        var points = new Dictionary<HtmlNode, double>();
        foreach (HtmlNode paragraph in _root.Descendants.Where(static node => node.Name is "p" or "pre" or "blockquote" or "li"))
        {
            // A list of links is a menu, not a text.
            int letters = paragraph.InnerText.Length;
            int linked = paragraph.Descendants.Where(static node => node.Name == "a").Sum(static link => link.InnerText.Length);
            double worth = letters - (2.0 * linked) - (paragraph.Name == "li" ? letters * 0.6 : 0);
            double share = 1;
            for (HtmlNode? above = paragraph.Parent; worth > 25 && above is not null && above.Name is not ("html" or "head") && share > 0.1; above = above.Parent)
            {
                points[above] = points.GetValueOrDefault(above) + (worth * share);
                share *= above.Name is "article" or "main" ? 0.5 : 0.75;
            }
        }

        if (points.Count > 0 && points.MaxBy(static pair => pair.Value) is { Value: > EnoughLetters } best)
        {
            // The heading often stands next to the text, not in it.
            HtmlNode found = best.Key;
            while (found.Find("h1") is null && found.Parent is { Name: "article" or "main" or "section" or "div" } parent && parent.Find("h1") is not null
                && parent.InnerText.Length < found.InnerText.Length * 1.5)
            {
                found = parent;
            }

            _article = found;
        }

        return _article;
    }
}
