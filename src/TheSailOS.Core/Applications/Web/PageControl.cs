namespace TheSailOS.Core.Applications.Web;

/// <summary>A field of a form as it was when the page was laid out. The view shows it without looking at the page, which may be changing.</summary>
/// <param name="Node">The element.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Style">How its text looks.</param>
public sealed record PageControl(HtmlNode Node, PageControlKind Kind, TextStyle Style)
{
    private const int MaximumOptions = 500;

    /// <summary>What stands in it.</summary>
    public string Value { get; private init; } = "";

    /// <summary>Goes up when a script changes <see cref="Value"/>.</summary>
    public int Stamp { get; private init; }

    public string Hint { get; private init; } = "";

    public bool IsChosen { get; private init; }

    public bool IsDisabled { get; private init; }

    public bool IsReadOnly { get; private init; }

    public bool TakesKeys { get; private init; }

    /// <summary>How many letters fit, or 0 if nobody has said it.</summary>
    public int MaximumLength { get; private init; }

    /// <summary>What a list offers.</summary>
    public IReadOnlyList<string> Options { get; private init; } = [];

    /// <summary>What is chosen from <see cref="Options"/>.</summary>
    public int Index { get; private init; } = -1;

    internal static PageControl Create(HtmlNode node)
    {
        PageControlKind kind = PageForm.GetKind(node);
        IReadOnlyList<HtmlNode> options = kind == PageControlKind.List ? [.. PageForm.GetOptions(node).Take(MaximumOptions)] : [];
        return new PageControl(node, kind, node.Style!.Text)
        {
            Value = kind == PageControlKind.List ? "" : PageForm.GetValue(node),
            Stamp = node.ValueStamp,
            Hint = node["placeholder"] ?? "",
            IsChosen = kind is PageControlKind.Box or PageControlKind.Choice && PageForm.IsChosen(node),
            IsDisabled = PageForm.IsDisabled(node),
            IsReadOnly = node["readonly"] is not null,
            TakesKeys = node["autofocus"] is not null,
            MaximumLength = int.TryParse(node["maxlength"], out int most) && most > 0 ? most : 0,
            Options = [.. options.Select(PageForm.GetLabel)],
            Index = options.Select(static (option, index) => (option, index)).FirstOrDefault(static pair => PageForm.IsChosen(pair.option), (null!, -1)).index,
        };
    }
}
