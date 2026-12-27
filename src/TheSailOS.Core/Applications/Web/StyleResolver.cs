using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>Finds out how each element of a page looks.</summary>
internal sealed class StyleResolver(StyleSheet sheet, double width)
{
    private const double MinimumFontSize = 9;
    private const double MaximumFontSize = 72;

    /// <summary>Pages leave a lot of room for things that are not there.</summary>
    private const double MaximumSpace = 80;

    /// <summary>For notes in the page.</summary>
    private static readonly PageStyle s_nothing = new(new TextStyle(16, CssColor.Black)) { Display = PageDisplay.None };

    private static readonly string[] s_fontSizes = ["", "10px", "13px", "16px", "18px", "24px", "32px", "48px"];

    /// <summary>What the elements look like if the page says nothing about them.</summary>
    internal const string Defaults = """
        html, body, address, article, aside, blockquote, center, dd, details, dialog, dir, div, dl, dt, fieldset, figcaption, figure, footer, form,
        h1, h2, h3, h4, h5, h6, header, hgroup, hr, legend, main, menu, nav, ol, p, pre, search, section, summary, ul, xmp, optgroup { display: block }
        head, script, style, title, meta, link, template, svg, math, iframe, object, embed, video, audio, canvas, map, area, datalist,
        progress, meter, param, source, track, noembed, noframes, colgroup, col, rp, [hidden], dialog, input[type=hidden], details:not([open]) > * { display: none }
        dialog[open], details > summary { display: block }
        input, textarea, select, button { font-size: 14px; color: #202023; text-transform: none; font-weight: normal; font-style: normal }
        button, input[type=submit], input[type=button], input[type=reset] { background: #ECECF0; border: 1px solid #8F8F9D; padding: 4px 12px }
        li { display: list-item }
        table { display: table }
        thead, tbody, tfoot { display: table-row-group }
        tr { display: table-row }
        td, th { display: table-cell; vertical-align: middle; padding: 1px }
        caption { display: block; text-align: center }
        body { margin: 8px }
        p, dl, ul, ol, menu, dir, pre, blockquote, figure { margin: 1em 0 }
        blockquote, figure { margin-left: 32px; margin-right: 32px }
        ul, ol, menu, dir { padding-left: 32px }
        ul ul, ul ol, ol ul, ol ol { margin: 0 }
        ol { list-style: decimal }
        ul ul { list-style: circle }
        dd { margin-left: 32px }
        h1 { font-size: 2em; margin: 0.67em 0 }
        h2 { font-size: 1.5em; margin: 0.83em 0 }
        h3 { font-size: 1.17em; margin: 1em 0 }
        h4 { margin: 1.33em 0 }
        h5 { font-size: 0.83em; margin: 1.67em 0 }
        h6 { font-size: 0.75em; margin: 2em 0 }
        h1, h2, h3, h4, h5, h6, b, strong, th, dt, summary, legend { font-weight: bold }
        h1, h2, h3, h4, h5, h6 { line-height: 1.25 }
        i, em, cite, var, dfn, address { font-style: italic }
        code, kbd, samp, tt, pre, xmp { font-family: monospace; font-size: 0.9em }
        pre code, pre kbd, pre samp { font-size: 1em }
        pre, xmp { white-space: pre }
        a[href] { color: #0D47A1; text-decoration: underline }
        u, ins { text-decoration: underline }
        s, strike, del { text-decoration: line-through }
        small, sub, sup { font-size: 0.83em }
        big { font-size: 1.17em }
        sub { vertical-align: sub }
        sup { vertical-align: super }
        center { text-align: center }
        th { text-align: center }
        mark { background: #FFF176; color: black }
        hr { margin: 0.5em 0; border-top: 1px solid #A0A0A0 }
        fieldset { border: 1px solid #A0A0A0; padding: 8px }
        """;

    public void Resolve(HtmlNode root, uint color)
    {
        var start = new PageStyle(new TextStyle(16, color)) { Display = PageDisplay.Block };
        var waiting = new Stack<(HtmlNode Node, PageStyle Parent)>();
        waiting.Push((root, start));
        while (waiting.TryPop(out var next))
        {
            (HtmlNode node, PageStyle parent) = next;
            if (!node.IsElement)
            {
                node.Style = node.IsText ? parent : s_nothing;
                continue;
            }

            node.Style = Resolve(node, parent);
            if (node.Style.Display != PageDisplay.None)
            {
                foreach (HtmlNode child in node.Children)
                {
                    child.Surroundings = node.Surroundings | node.Bits;
                    waiting.Push((child, node.Style));
                }
            }
        }
    }

    private PageStyle Resolve(HtmlNode node, PageStyle parent)
    {
        // What is inherited stays, everything else begins anew.
        var style = new PageStyle(parent.Text.Raise == 0 ? parent.Text : parent.Text with { Raise = 0 })
        {
            Alignment = parent.Alignment,
            LineHeight = parent.LineHeight,
            KeepsSpaces = parent.KeepsSpaces,
            IsUpperCase = parent.IsUpperCase,
            IsHidden = parent.IsHidden,
            Marker = parent.Marker,
        };
        var box = new Box();
        List<CssRule> rules = sheet.FindRules(node);

        // The size of the font comes first, because other lengths are counted in it.
        foreach (bool isFont in new[] { true, false })
        {
            foreach (CssRule rule in rules)
            {
                if (!rule.IsOwn)
                {
                    ApplyAll(rule.Declarations, isImportant: false);
                }
            }

            ApplyAll(ReadAttributes(node), isImportant: false);
            foreach (bool isImportant in new[] { false, true })
            {
                foreach (CssRule rule in rules)
                {
                    if (rule.IsOwn)
                    {
                        ApplyAll(rule.Declarations, isImportant);
                    }
                }

                if (node["style"] is { } own)
                {
                    ApplyAll(StyleSheet.ParseDeclarations(own), isImportant);
                }
            }

            void ApplyAll(CssDeclaration[] declarations, bool isImportant)
            {
                foreach (CssDeclaration declaration in declarations)
                {
                    if (declaration.IsImportant == isImportant
                        && declaration.Property is CssProperty.FontSize or CssProperty.Font == isFont
                        && sheet.Resolve(declaration.Value) is { } value)
                    {
                        style = isFont ? ApplyFont(style, parent, declaration.Property, value) : Apply(style, parent, box, declaration.Property, value);
                    }
                }
            }
        }

        return box.Finish(style, width);
    }

    /// <summary>What old pages say in attributes.</summary>
    private static CssDeclaration[] ReadAttributes(HtmlNode node)
    {
        var result = new List<CssDeclaration>();
        Add(CssProperty.Background, node["bgcolor"]);
        if (node.Name == "font")
        {
            Add(CssProperty.Color, node["color"]);
            if (int.TryParse(node["size"], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int size))
            {
                Add(CssProperty.FontSize, s_fontSizes[Math.Clamp(node["size"]![0] is '+' or '-' ? 3 + size : size, 1, 7)]);
            }
        }
        else if (node.Name == "body")
        {
            Add(CssProperty.Color, node["text"]);
        }

        if (node["align"] is { } align && node.Name is not ("img" or "table"))
        {
            Add(CssProperty.TextAlign, align);
        }
        else if (node.Name == "table" && string.Equals(node["align"], "center", StringComparison.OrdinalIgnoreCase))
        {
            Add(CssProperty.Margin, "0 auto");
        }

        if (node.Name is "table" or "td" or "th" or "hr" && node["width"] is { } width)
        {
            Add(CssProperty.Width, double.TryParse(width, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? width + "px" : width);
        }

        // The number of a table is for its cells.
        if (node.Name is "td" or "th")
        {
            HtmlNode? table = node.Parent;
            while (table is not null && table.Name != "table")
            {
                table = table.Parent;
            }

            if (table?["border"] is { } border && border != "0")
            {
                Add(CssProperty.Border, "1px solid #A0A0A0");
            }

            if (double.TryParse(table?["cellpadding"], NumberStyles.Float, CultureInfo.InvariantCulture, out double padding))
            {
                Add(CssProperty.Padding, string.Create(CultureInfo.InvariantCulture, $"{padding}px"));
            }

            Add(CssProperty.VerticalAlign, node["valign"] ?? node.Parent?["valign"]);
        }

        return [.. result];

        void Add(CssProperty property, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                result.Add(new CssDeclaration(property, value, IsImportant: false));
            }
        }
    }

    private static PageStyle ApplyFont(PageStyle style, PageStyle parent, CssProperty property, string value)
    {
        string size = value;
        if (property == CssProperty.Font)
        {
            // Such as "italic bold 12px/1.5 Georgia, serif": the size is the first part that is a length.
            size = value.Split(' ').Select(static part => part.Split('/')[0]).FirstOrDefault(static part => CssLength.Parse(part) is { Unit: not CssUnit.None }) ?? "";
        }

        double? pixels = size switch
        {
            "xx-small" => 10,
            "x-small" => 11,
            "small" => 13,
            "medium" or "initial" => 16,
            "large" => 18,
            "x-large" => 24,
            "xx-large" => 32,
            "smaller" => parent.Text.Size * 0.83,
            "larger" => parent.Text.Size * 1.2,
            _ => ParseFontSize(size, parent.Text.Size),
        };
        return pixels is { } found ? style with { Text = style.Text with { Size = Math.Round(Math.Clamp(found, MinimumFontSize, MaximumFontSize), 1) } } : style;
    }

    /// <summary>Also the sizes that grow with the window, such as <c>clamp(1rem, 2vw, 2rem)</c>: there the first length counts.</summary>
    private static double? ParseFontSize(string value, double parentSize)
    {
        int open = value.IndexOf('(', StringComparison.Ordinal);
        string text = open > 0 ? value[(open + 1)..].TrimEnd(')').Split(',')[0] : value;
        return CssLength.Parse(text) is { Unit: not CssUnit.None, Value: > 0 } length ? length.ToPixels(parentSize, parentSize) : null;
    }

    private static PageStyle Apply(PageStyle style, PageStyle parent, Box box, CssProperty property, string value)
    {
        double size = style.Text.Size;
        switch (property)
        {
            case CssProperty.Color:
                return value is "inherit" or "currentcolor" ? style with { Text = style.Text with { Color = parent.Text.Color } }
                    : CssColor.Parse(value) is { } color && color >> 24 > 40 ? style with { Text = style.Text with { Color = color | 0xFF000000 } }
                    : style;
            case CssProperty.Background:
                return ParseBackground(value) is { } background ? style with { Background = background } : style;
            case CssProperty.FontWeight:
                return style with
                {
                    Text = style.Text with
                    {
                        IsBold = value switch
                        {
                            "bold" or "bolder" => true,
                            "normal" or "lighter" => false,
                            _ => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int weight) ? weight >= 600 : style.Text.IsBold,
                        },
                    },
                };
            case CssProperty.FontStyle:
                return style with { Text = style.Text with { IsItalic = value.StartsWith("italic", StringComparison.Ordinal) || value.StartsWith("oblique", StringComparison.Ordinal) } };
            case CssProperty.FontFamily:
                return style with { Text = style.Text with { IsMonospace = IsMonospace(value) } };
            case CssProperty.LineHeight:
                return CssLength.Parse(value) is { Value: > 0 } height
                    ? style with { LineHeight = Math.Clamp(height.Unit == CssUnit.None ? height.Value : height.ToPixels(size, size) / size, 1.1, 2.5) }
                    : style;
            case CssProperty.TextAlign:
                return style with
                {
                    Alignment = value.ToUpperInvariant() switch
                    {
                        "CENTER" or "MIDDLE" or "-WEBKIT-CENTER" => PageAlignment.Center,
                        "RIGHT" or "END" => PageAlignment.End,
                        _ => PageAlignment.Start,
                    },
                };
            case CssProperty.TextDecoration:
                return style with
                {
                    Text = style.Text with
                    {
                        IsUnderlined = value.Contains("underline", StringComparison.Ordinal),
                        IsStruck = value.Contains("line-through", StringComparison.Ordinal),
                    },
                };
            case CssProperty.TextTransform:
                return style with { IsUpperCase = value == "uppercase" };
            case CssProperty.WhiteSpace:
                return style with { KeepsSpaces = value.StartsWith("pre", StringComparison.Ordinal) && value != "pre-line" };
            case CssProperty.ListStyle:
                return style with { Marker = value.Split(' ')[0] };
            case CssProperty.VerticalAlign:
                return value switch
                {
                    "super" or "sup" => style with { Text = style.Text with { Raise = size * 0.4 } },
                    "sub" => style with { Text = style.Text with { Raise = -size * 0.2 } },
                    "middle" => style with { VerticalAlignment = PageAlignment.Center },
                    "bottom" => style with { VerticalAlignment = PageAlignment.End },
                    "top" or "baseline" => style with { VerticalAlignment = PageAlignment.Start },
                    _ => style,
                };
            case CssProperty.Visibility:
                return style with { IsHidden = value is "hidden" or "collapse" };
            case CssProperty.Opacity:
                return style with { IsClear = value.TrimEnd('%') is "0" or "0.0" or ".0" };
            case CssProperty.Display:
                return ParseDisplay(value) is { } display ? style with { Display = display } : style;
            case CssProperty.Width:
                return style with { Width = CssLength.Parse(value) };
            case CssProperty.MaxWidth:
                return style with { MaximumWidth = CssLength.Parse(value) };
            case CssProperty.Height:
                return style with { Height = CssLength.Parse(value) };
            default:
                box.Apply(property, value, size);
                return style;
        }
    }

    private static bool IsMonospace(string value) =>
        value.Contains("mono", StringComparison.OrdinalIgnoreCase)
        || value.Contains("courier", StringComparison.OrdinalIgnoreCase)
        || value.Contains("consolas", StringComparison.OrdinalIgnoreCase);

    private static uint? ParseBackground(string value)
    {
        if (value is "none" or "initial" or "unset")
        {
            return CssColor.Transparent;
        }

        // The colour may stand anywhere between a picture and its place.
        return CssColor.Parse(value) ?? StyleSheet.SplitOutside(value, ' ').Select(CssColor.Parse).FirstOrDefault(static color => color is not null);
    }

    private static PageDisplay? ParseDisplay(string value) => value switch
    {
        "none" => PageDisplay.None,
        "inline" or "inline-block" or "inline-flex" or "inline-grid" or "inline-table" or "contents" or "ruby" => PageDisplay.Inline,
        "block" or "flow-root" or "grid" => PageDisplay.Block,
        "list-item" => PageDisplay.ListItem,
        "flex" => PageDisplay.Row,
        "table" => PageDisplay.Table,
        "table-row-group" or "table-header-group" or "table-footer-group" => PageDisplay.TableGroup,
        "table-row" => PageDisplay.TableRow,
        "table-cell" => PageDisplay.TableCell,
        _ => null,
    };

    /// <summary>Everything around an element, side by side: top, right, bottom, left.</summary>
    private sealed class Box
    {
        private readonly CssLength?[] _margin = [default(CssLength), default(CssLength), default(CssLength), default(CssLength)];
        private readonly CssLength?[] _padding = [default(CssLength), default(CssLength), default(CssLength), default(CssLength)];
        private readonly double[] _border = new double[4];
        private readonly bool[] _isBorderVisible = new bool[4];
        private uint _borderColor;
        private bool _isColumn;
        private bool _isOutOfPlace;
        private bool _isClipped;
        private bool _isFarAway;

        public void Apply(CssProperty property, string value, double fontSize)
        {
            switch (property)
            {
                case CssProperty.Margin:
                    SetAll(_margin, value);
                    break;
                case >= CssProperty.MarginTop and <= CssProperty.MarginLeft:
                    _margin[property - CssProperty.MarginTop] = CssLength.Parse(value);
                    break;
                case CssProperty.Padding:
                    SetAll(_padding, value);
                    break;
                case >= CssProperty.PaddingTop and <= CssProperty.PaddingLeft:
                    _padding[property - CssProperty.PaddingTop] = CssLength.Parse(value);
                    break;
                case CssProperty.Border:
                    for (int side = 0; side < 4; side++)
                    {
                        SetBorder(side, value, fontSize);
                    }

                    break;
                case >= CssProperty.BorderTop and <= CssProperty.BorderLeft:
                    SetBorder(property - CssProperty.BorderTop, value, fontSize);
                    break;
                case CssProperty.BorderWidth:
                    var widths = new CssLength?[4];
                    SetAll(widths, value);
                    for (int side = 0; side < 4; side++)
                    {
                        _border[side] = widths[side]?.ToPixels(fontSize, 0) ?? 1;
                    }

                    break;
                case CssProperty.BorderStyle:
                    string[] styles = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    for (int side = 0; side < 4; side++)
                    {
                        _isBorderVisible[side] = Pick(styles, side) is not ("none" or "hidden");
                        _border[side] = _border[side] == 0 && _isBorderVisible[side] ? 1 : _border[side];
                    }

                    break;
                case CssProperty.BorderColor:
                    _borderColor = CssColor.Parse(value) ?? CssColor.Parse(value.Split(' ')[0]) ?? _borderColor;
                    break;
                case CssProperty.FlexDirection:
                    _isColumn = value.StartsWith("column", StringComparison.Ordinal);
                    break;
                case CssProperty.Position:
                    _isOutOfPlace = value is "absolute" or "fixed";
                    break;
                case CssProperty.Clip:
                    _isClipped = value.StartsWith("rect", StringComparison.Ordinal) || value.StartsWith("inset(50%", StringComparison.Ordinal) || value.StartsWith("inset(100%", StringComparison.Ordinal);
                    break;
                case CssProperty.Left:
                    _isFarAway = CssLength.Parse(value) is { Value: < -500 };
                    break;
            }
        }

        public PageStyle Finish(PageStyle style, double width)
        {
            // Texts for people who hear a page instead of seeing it.
            bool isUnseen = _isOutOfPlace && (_isClipped || _isFarAway || (style.Width is { Unit: CssUnit.Pixel, Value: <= 1 } && style.Height is { Unit: CssUnit.Pixel, Value: <= 1 }));
            double size = style.Text.Size;
            return style with
            {
                Display = isUnseen ? PageDisplay.None
                    : style.Display == PageDisplay.Row && _isColumn ? PageDisplay.Block
                    : _isOutOfPlace && style.Display == PageDisplay.Inline ? PageDisplay.Block
                    : style.Display,
                Margin = ToEdges(_margin),
                Padding = ToEdges(_padding),
                Border = new PageEdges(Line(0), Line(1), Line(2), Line(3)),
                BorderColor = _borderColor == 0 ? style.Text.Color : _borderColor,
                IsCentered = _margin[1] is null && _margin[3] is null,
            };

            double Line(int side) => _isBorderVisible[side] ? Math.Clamp(_border[side], 0, 20) : 0;

            PageEdges ToEdges(CssLength?[] lengths) => new(
                Space(lengths[0], MaximumSpace), Space(lengths[1], width), Space(lengths[2], MaximumSpace), Space(lengths[3], width));

            double Space(CssLength? length, double most) => Math.Clamp(length?.ToPixels(size, width) ?? 0, 0, most);
        }

        private static string Pick(string[] values, int side) => values.Length switch
        {
            0 => "",
            1 => values[0],
            2 => values[side % 2],
            3 => values[side == 3 ? 1 : side],
            _ => values[side],
        };

        private static void SetAll(CssLength?[] target, string value)
        {
            string[] values = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int side = 0; side < 4; side++)
            {
                target[side] = CssLength.Parse(Pick(values, side));
            }
        }

        private void SetBorder(int side, string value, double fontSize)
        {
            string[] parts = [.. StyleSheet.SplitOutside(value, ' ')];
            _isBorderVisible[side] = !parts.Any(static part => part is "none" or "hidden" or "0") && parts.Length > 1;
            _border[side] = parts.Select(CssLength.Parse).FirstOrDefault(static length => length is not null)?.ToPixels(fontSize, 0) ?? 1;
            _borderColor = parts.Select(CssColor.Parse).FirstOrDefault(static color => color is not null) ?? _borderColor;
        }
    }
}
