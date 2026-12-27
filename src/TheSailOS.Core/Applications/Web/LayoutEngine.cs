using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>
/// Puts the elements of a page below each other. That is the way of a book, not the one of a poster: what a page wants
/// to have side by side or over each other stands in the order of its text. Only tables have columns.
/// </summary>
/// <param name="measurer">Knows the fonts.</param>
/// <param name="getPictureSize">The size of a picture by its address, or <see langword="null"/> while it is not here.</param>
internal sealed class LayoutEngine(ITextMeasurer measurer, Func<string, (int Width, int Height)?> getPictureSize)
{
    private const double Gap = 14;
    private const int MaximumTableDepth = 6;

    private readonly List<PageFragment> _fragments = [];
    private readonly List<PageBox> _boxes = [];
    private readonly List<string> _links = [];
    private readonly Dictionary<string, double> _places = [];
    private readonly Dictionary<HtmlNode, (double Least, double Most)> _widths = [];
    private int _tableDepth;

    public PageLayout Run(HtmlNode root, double width, int version = 0)
    {
        var flow = new PageFlow(measurer, _fragments, 0, 0, width);
        LayBlock(root, flow, -1);
        flow.FinishLine();
        flow.Settle();
        return new PageLayout(width, Math.Ceiling(flow.Y), _fragments, _boxes, _links, _places) { Version = version };
    }

    private static bool IsShown(HtmlNode node) => node.Style is { Display: not PageDisplay.None };

    private void Walk(HtmlNode parent, PageFlow flow, int link)
    {
        int number = int.TryParse(parent["start"], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int start) ? start : 1;
        bool isRow = parent.Style!.Display == PageDisplay.Row;
        foreach (HtmlNode child in parent.Children)
        {
            flow.Source = parent;
            PageStyle style = child.Style!;
            if (child.IsText)
            {
                if (!style.IsHidden)
                {
                    flow.AddText(child.Text, style, link);
                }

                continue;
            }

            if (!IsShown(child))
            {
                continue;
            }

            NotePlace(child, flow);
            int childLink = child.Name == "a" && child["href"] is { } address ? AddLink(address) : link;
            switch (child.Name)
            {
                case "br":
                    flow.Break(style);
                    continue;
                case "img":
                    LayPicture(child, flow, childLink);
                    continue;
                case "wbr":
                    continue;
                case "input" or "select" or "textarea" or "button":
                    LayControl(child, flow);
                    continue;
            }

            // Short things in a row, such as the entries of a menu, stand side by side. So do blocks that a page has put into a line.
            if (style.Display == PageDisplay.Inline || (isRow && IsShort(child)))
            {
                double before = isRow ? Gap : style.Margin.Left + style.Padding.Left;
                flow.AddSpace(before, style);
                Walk(child, flow, childLink);
                flow.AddSpace(isRow ? 0 : style.Margin.Right + style.Padding.Right, style);
                continue;
            }

            if (style.Display == PageDisplay.Table && _tableDepth < MaximumTableDepth)
            {
                LayTable(child, flow, childLink);
                continue;
            }

            string? marker = style.Display == PageDisplay.ListItem ? GetMarker(style.Marker, number++) : null;
            LayBlock(child, flow, childLink, marker);
        }
    }

    private static string? GetMarker(string kind, int number) => kind switch
    {
        "none" => null,
        "decimal" or "decimal-leading-zero" => number.ToString(CultureInfo.InvariantCulture) + ".",
        "lower-alpha" or "lower-latin" => (char)('a' + ((Math.Max(number, 1) - 1) % 26)) + ".",
        "upper-alpha" or "upper-latin" => (char)('A' + ((Math.Max(number, 1) - 1) % 26)) + ".",
        "circle" => "◦",
        "square" => "▪",
        _ => "•",
    };

    /// <summary>Whether something has only text in it, so that it can stand in a line.</summary>
    private static bool IsShort(HtmlNode node)
    {
        const int MaximumLetters = 60;
        int letters = 0;
        foreach (HtmlNode inner in node.Descendants)
        {
            letters += inner.IsText ? inner.Text.AsSpan().Trim().Length : 0;
            if (letters > MaximumLetters || (!inner.IsText && inner.Style is { Display: PageDisplay.Table or PageDisplay.ListItem } or { Display: PageDisplay.Block, Border.IsEmpty: false }))
            {
                return false;
            }
        }

        return !node.Descendants.Any(static inner => inner.Name is "p" or "h1" or "h2" or "h3" or "h4");
    }

    private void NotePlace(HtmlNode node, PageFlow flow)
    {
        if ((node["id"] ?? (node.Name == "a" ? node["name"] : null)) is { Length: > 0 } name)
        {
            if (node.Style!.Display != PageDisplay.Inline)
            {
                flow.FinishLine();
            }

            _places.TryAdd(name, flow.Y + flow.PendingMargin);
        }
    }

    private int AddLink(string address)
    {
        _links.Add(address);
        return _links.Count - 1;
    }

    private void LayPicture(HtmlNode node, PageFlow flow, int link)
    {
        PageStyle style = node.Style!;
        string source = GetPictureSource(node) ?? "";
        string description = node["alt"]?.Trim() ?? "";
        (int Width, int Height)? real = source.Length > 0 ? getPictureSize(source) : null;
        double? width = style.Width?.ToPixels(style.Text.Size, flow.Width) ?? ReadLength(node["width"], flow.Width);
        double? height = style.Height is { Unit: not CssUnit.Percent } tall ? tall.ToPixels(style.Text.Size, 0) : ReadLength(node["height"], 0);
        if (style.MaximumWidth?.ToPixels(style.Text.Size, flow.Width) is { } most && (width ?? real?.Width) > most)
        {
            (width, height) = (most, null);
        }

        if (width is < 3 || height is < 3 || style.IsHidden)
        {
            // Only there to count visitors.
            return;
        }

        if (real is null)
        {
            // It is not here yet, or never will be. Its words stand in its place.
            if (description.Length > 0)
            {
                flow.AddText(description, style with { Text = style.Text with { IsItalic = true } }, link);
            }

            return;
        }

        double ratio = (double)real.Value.Height / real.Value.Width;
        double finalWidth = width ?? (height / ratio) ?? real.Value.Width;
        flow.AddPicture(source, description, finalWidth, width is not null && height is not null ? height.Value : finalWidth * ratio, style, link);
    }

    /// <summary>The address of a picture. Many pages load them with a script and keep the address somewhere else until then.</summary>
    internal static string? GetPictureSource(HtmlNode node)
    {
        string? source = node["src"];
        if (string.IsNullOrWhiteSpace(source) || source.StartsWith("data:image/gif", StringComparison.Ordinal) || source.StartsWith("data:image/svg", StringComparison.Ordinal))
        {
            source = node["data-src"] ?? node["data-original"] ?? (node["srcset"] ?? node["data-srcset"])?.Split(',')[0].Trim().Split(' ')[0];
        }

        return string.IsNullOrWhiteSpace(source) ? null : source.Trim();
    }

    /// <summary>A field stands in the line like a word. If the page wants it as a block, it gets a line of its own.</summary>
    private void LayControl(HtmlNode node, PageFlow flow)
    {
        PageStyle style = node.Style!;
        if (style.IsHidden || (style.IsClear && PageForm.GetKind(node) is PageControlKind.Box or PageControlKind.Choice))
        {
            return;
        }

        if (style.Display != PageDisplay.Inline)
        {
            flow.FinishLine();
            flow.PendingMargin = Math.Max(flow.PendingMargin, style.Margin.Top);
        }

        (string label, double width, double height) = MeasureControl(node, flow.Width);
        flow.AddSpace(style.Margin.Left, style);
        flow.AddControl(PageControl.Create(node), label, width, height, style);
        flow.AddSpace(style.Margin.Right, style);
        if (style.Display != PageDisplay.Inline)
        {
            flow.FinishLine();
            flow.PendingMargin = Math.Max(flow.PendingMargin, style.Margin.Bottom);
        }
    }

    private (string Label, double Width, double Height) MeasureControl(HtmlNode node, double available)
    {
        const double Side = 9;
        const double BoxSize = 18;
        const double Arrow = 26;
        PageStyle style = node.Style!;
        double size = style.Text.Size;
        double line = Math.Round(size * 1.35);
        double height = line + 12;
        double width;
        string label = "";
        switch (PageForm.GetKind(node))
        {
            case PageControlKind.Box or PageControlKind.Choice:
                return ("", BoxSize, BoxSize);
            case PageControlKind.Button:
                label = PageForm.GetLabel(node);
                height = Math.Max(line + 8, line + style.Padding.Height + style.Border.Height);
                width = measurer.Measure(style.IsUpperCase ? label.ToUpperInvariant() : label, style.Text) + Math.Max(16, style.Padding.Width + style.Border.Width);
                break;
            case PageControlKind.List:
                width = PageForm.GetOptions(node).Select(option => measurer.Measure(PageForm.GetLabel(option), style.Text)).DefaultIfEmpty(60).Max() + (2 * Side) + Arrow;
                break;
            case PageControlKind.Text:
                width = (ReadCount(node["cols"], 30) * size * 0.55) + (2 * Side);
                height = (ReadCount(node["rows"], 2) * line) + 14;
                break;
            default:
                width = (ReadCount(node["size"], 22) * size * 0.55) + (2 * Side);
                break;
        }

        // Narrow columns that stand below each other here would leave a field of the width of a letter.
        double least = Math.Min(available, PageForm.GetKind(node) == PageControlKind.Button ? 24 : 60);
        width = Math.Clamp(style.Width is { Unit: not CssUnit.None } wanted ? Math.Max(wanted.ToPixels(size, available), wanted.Unit == CssUnit.Percent ? width : 0) : width, least, available);
        if (style.Height is { Unit: not CssUnit.Percent } tall)
        {
            height = Math.Clamp(tall.ToPixels(size, 0), height - 6, 600);
        }

        return (style.IsUpperCase ? label.ToUpperInvariant() : label, Math.Ceiling(width), Math.Ceiling(height));

        static int ReadCount(string? text, int usual) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0 ? Math.Min(count, 200) : usual;
    }

    private static double? ReadLength(string? text, double whole) =>
        text is not null && CssLength.Parse(text) is { Value: > 0 } length && (length.Unit != CssUnit.Percent || whole > 0) ? length.ToPixels(16, whole) : null;

    private void LayBlock(HtmlNode node, PageFlow flow, int link, string? marker = null)
    {
        PageStyle style = node.Style!;
        flow.FinishLine();
        double available = Math.Max(20, flow.Width - style.Margin.Width);
        double width = Limit(style, available, out bool isLimited);
        double x = flow.X + style.Margin.Left + (style.IsCentered && isLimited ? (available - width) / 2 : 0);
        PageEdges border = style.Border;
        PageEdges padding = style.Padding;
        bool isBox = style.Background >> 24 > 0 || !border.IsEmpty;
        flow.PendingMargin = Math.Max(flow.PendingMargin, style.Margin.Top);
        if (isBox || border.Top + padding.Top > 0)
        {
            flow.Settle();
        }

        double top = flow.Y;
        int first = _fragments.Count;
        var room = new PageBox(node, x, top, width);
        _boxes.Add(room);
        PageFragment[] boxes = isBox ? AddBoxes(node, x, top, width) : [];
        double inset = border.Left + padding.Left;
        var inner = new PageFlow(measurer, _fragments, x + inset, top + border.Top + padding.Top, Math.Max(20, width - inset - border.Right - padding.Right))
        {
            PendingMargin = flow.PendingMargin,
        };
        if (marker is not null)
        {
            inner.SetMarker(marker, style);
        }

        Walk(node, inner, link);
        inner.FinishLine();
        double end = border.Bottom + padding.Bottom;
        if (isBox || end > 0)
        {
            inner.Settle();
        }

        double bottom = inner.Y + end;
        if (boxes.Length > 0)
        {
            bool isEmpty = _fragments.Count == first + boxes.Length && inner.Y - top <= border.Top + padding.Top;
            if (isEmpty && style.Height is { Unit: not CssUnit.Percent } height)
            {
                bottom = Math.Max(bottom, top + Math.Min(200, height.ToPixels(style.Text.Size, 0)));
            }

            SetHeight(boxes, style, top, bottom - top);
        }

        room.Height = bottom - top;
        flow.Y = bottom;
        flow.PendingMargin = Math.Max(inner.PendingMargin, style.Margin.Bottom);
    }

    private static double Limit(PageStyle style, double available, out bool isLimited)
    {
        double outside = style.Padding.Width + style.Border.Width;
        double width = available;
        if (style.Width is { Unit: not CssUnit.None } wanted)
        {
            // Columns side by side become narrow strips below each other, unless they get all the room there is.
            double asked = wanted.ToPixels(style.Text.Size, available) + (wanted.Unit == CssUnit.Percent ? 0 : outside);
            width = wanted.Unit == CssUnit.Percent && asked < available * 0.6 ? available : Math.Min(available, Math.Max(asked, Math.Min(available, 200)));
        }

        if (style.MaximumWidth is { Unit: not CssUnit.None } most)
        {
            width = Math.Min(width, Math.Max(most.ToPixels(style.Text.Size, available) + outside, Math.Min(available, 200)));
        }

        isLimited = width < available;
        return width;
    }

    /// <summary>The background and the four lines around it. Their heights come later.</summary>
    private PageFragment[] AddBoxes(HtmlNode node, double x, double y, double width)
    {
        PageStyle style = node.Style!;
        PageFragment[] boxes =
        [
            new() { X = x, Y = y, Width = width, Color = style.Background },
            new() { X = x, Y = y, Width = width, Color = style.BorderColor },
            new() { X = x, Y = y, Width = width, Color = style.BorderColor },
            new() { X = x, Y = y, Width = style.Border.Left, Color = style.BorderColor },
            new() { X = x + width - style.Border.Right, Y = y, Width = style.Border.Right, Color = style.BorderColor },
        ];
        _fragments.AddRange(boxes);
        return boxes;
    }

    private static void SetHeight(PageFragment[] boxes, PageStyle style, double top, double height)
    {
        if (boxes.Length == 0)
        {
            return;
        }

        boxes[0].Height = style.Background >> 24 > 0 ? height : 0;
        boxes[1].Height = style.Border.Top;
        boxes[2].Height = style.Border.Bottom;
        boxes[2].Y = top + height - style.Border.Bottom;
        boxes[3].Height = boxes[4].Height = height;
    }

    private void LayTable(HtmlNode table, PageFlow flow, int link)
    {
        PageStyle style = table.Style!;
        flow.FinishLine();
        flow.PendingMargin = Math.Max(flow.PendingMargin, style.Margin.Top);
        foreach (HtmlNode caption in table.Children.Where(static child => child.Name == "caption"))
        {
            if (IsShown(caption))
            {
                LayBlock(caption, flow, link);
            }
        }

        flow.FinishLine();
        flow.Settle();
        TableGrid grid = TableGrid.Create(table);
        if (grid.ColumnCount == 0)
        {
            return;
        }

        _tableDepth++;
        double available = Math.Max(20, flow.Width - style.Margin.Width);
        double[] columns = ChooseColumns(grid, style, available);
        double width = columns.Sum();
        double x = flow.X + style.Margin.Left + (style.IsCentered || style.Alignment == PageAlignment.Center ? Math.Max(0, (available - width) / 2) : 0);
        double top = flow.Y;
        bool isBox = style.Background >> 24 > 0 || !style.Border.IsEmpty;
        var room = new PageBox(table, x, top, width);
        _boxes.Add(room);
        PageFragment[] boxes = isBox ? AddBoxes(table, x, top, width) : [];
        double y = LayRows(grid, columns, x, top, link);
        room.Height = y - top;
        if (isBox)
        {
            SetHeight(boxes, style, top, y - top);
        }

        _tableDepth--;
        flow.Y = y;
        flow.PendingMargin = Math.Max(style.Margin.Bottom, 4);
    }

    private double LayRows(TableGrid grid, double[] columns, double x, double y, int link)
    {
        // Cells over several rows end with a later one.
        var open = new List<(TableCell Cell, PageFragment[] Boxes, int First, int Last, int FirstRoom, int LastRoom, double Top, double Bottom)>();
        for (int row = 0; row < grid.Rows.Count; row++)
        {
            double top = y;
            double bottom = top;
            HtmlNode element = grid.Rows[row].Element;
            NotePlace(element, new PageFlow(measurer, _fragments, x, top, 1));
            PageFragment? band = null;
            var line = new PageBox(element, x, top, columns.Sum());
            _boxes.Add(line);
            if (element.Style is { Background: var color } && color >> 24 > 0)
            {
                band = new PageFragment { X = x, Y = top, Width = columns.Sum(), Color = color };
                _fragments.Add(band);
            }

            foreach (TableCell cell in grid.Rows[row].Cells)
            {
                PageStyle style = cell.Element.Style!;
                double left = x + columns[..cell.Column].Sum();
                double width = columns[cell.Column..(cell.Column + cell.ColumnSpan)].Sum();
                int first = _fragments.Count;
                int firstRoom = _boxes.Count;
                _boxes.Add(new PageBox(cell.Element, left, top, width));
                PageFragment[] boxes = style.Background >> 24 > 0 || !style.Border.IsEmpty ? AddBoxes(cell.Element, left, top, width) : [];
                double inset = style.Border.Left + style.Padding.Left;
                var flow = new PageFlow(measurer, _fragments, left + inset, top + style.Border.Top + style.Padding.Top, Math.Max(10, width - inset - style.Border.Right - style.Padding.Right));
                NotePlace(cell.Element, flow);
                Walk(cell.Element, flow, link);
                flow.FinishLine();
                flow.Settle();
                double end = flow.Y + style.Border.Bottom + style.Padding.Bottom;
                open.Add((cell, boxes, first, _fragments.Count, firstRoom, _boxes.Count, top, end));
            }

            foreach (var item in open.Where(item => item.Cell.LastRow == row))
            {
                bottom = Math.Max(bottom, item.Bottom);
            }

            foreach (var item in open.Where(item => item.Cell.LastRow == row))
            {
                PageStyle style = item.Cell.Element.Style!;
                SetHeight(item.Boxes, style, item.Top, bottom - item.Top);
                double shift = style.VerticalAlignment switch
                {
                    PageAlignment.Center => Math.Round((bottom - item.Bottom) / 2),
                    PageAlignment.End => bottom - item.Bottom,
                    _ => 0,
                };
                for (int i = item.First + item.Boxes.Length; shift > 0 && i < item.Last; i++)
                {
                    _fragments[i].Y += shift;
                }

                _boxes[item.FirstRoom].Height = bottom - item.Top;
                for (int i = item.FirstRoom + 1; shift > 0 && i < item.LastRoom; i++)
                {
                    _boxes[i].Y += shift;
                }
            }

            open.RemoveAll(item => item.Cell.LastRow == row);
            if (band is not null)
            {
                band.Height = bottom - top;
            }

            line.Height = bottom - top;
            y = bottom;
        }

        return y;
    }

    /// <summary>Every column gets as much as its text needs, and if there is not enough room, a fair part of it.</summary>
    private double[] ChooseColumns(TableGrid grid, PageStyle style, double available)
    {
        double[] least = new double[grid.ColumnCount];
        double[] most = new double[grid.ColumnCount];
        foreach (TableCell cell in grid.Rows.SelectMany(static row => row.Cells).OrderBy(static cell => cell.ColumnSpan))
        {
            (double cellLeast, double cellMost) = MeasureWidth(cell.Element);
            PageStyle cellStyle = cell.Element.Style!;
            double outside = cellStyle.Padding.Width + cellStyle.Border.Width;
            if (cellStyle.Width is { Unit: not CssUnit.None } wanted)
            {
                cellMost = Math.Max(cellLeast, wanted.ToPixels(cellStyle.Text.Size, available));
            }

            Spread(least, cell, cellLeast + outside);
            Spread(most, cell, cellMost + outside);
        }

        double wantedWidth = Math.Min(available, style.Width is { Unit: not CssUnit.None } width ? width.ToPixels(style.Text.Size, available) : most.Sum());
        double leastSum = least.Sum();
        double mostSum = Math.Max(most.Sum(), 1);
        double[] result = new double[grid.ColumnCount];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = wantedWidth >= mostSum ? most[i] * wantedWidth / mostSum
                : wantedWidth <= leastSum ? least[i] * wantedWidth / leastSum
                : least[i] + ((most[i] - least[i]) * (wantedWidth - leastSum) / (mostSum - leastSum));
        }

        return result;

        // A cell over several columns widens all of them, if they are not wide enough together.
        static void Spread(double[] columns, TableCell cell, double wanted)
        {
            Span<double> part = columns.AsSpan(cell.Column, cell.ColumnSpan);
            double sum = 0;
            foreach (double column in part)
            {
                sum += column;
            }

            for (int i = 0; i < part.Length && wanted > sum; i++)
            {
                part[i] += (wanted - sum) / part.Length;
            }
        }
    }

    /// <summary>How narrow something can be, and how wide it would like to be.</summary>
    private (double Least, double Most) MeasureWidth(HtmlNode node)
    {
        if (_widths.TryGetValue(node, out var known))
        {
            return known;
        }

        double least = 0;
        double most = 0;
        double line = 0;
        foreach (HtmlNode child in node.Children)
        {
            PageStyle style = child.Style!;
            if (child.IsText)
            {
                foreach (string part in style.KeepsSpaces ? child.Text.Split('\n') : child.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                {
                    double length = measurer.Measure(style.IsUpperCase ? part.ToUpperInvariant() : part, style.Text);
                    least = Math.Max(least, Math.Min(length, 260));
                    line += length + (style.Text.Size * 0.3);
                    if (style.KeepsSpaces)
                    {
                        EndLine();
                    }
                }

                continue;
            }

            if (!IsShown(child))
            {
                continue;
            }

            if (child.Name == "br")
            {
                EndLine();
                continue;
            }

            if (child.Name == "img")
            {
                (int Width, int Height)? real = GetPictureSource(child) is { } source ? getPictureSize(source) : null;
                double picture = real is null ? 0 : ReadLength(child["width"], 0) ?? real.Value.Width;
                least = Math.Max(least, Math.Min(picture, 120));
                line += picture;
                continue;
            }

            if (child.Name is "input" or "select" or "textarea" or "button")
            {
                double control = MeasureControl(child, 400).Width;
                least = Math.Max(least, Math.Min(control, 90));
                line += control + style.Margin.Width;
                continue;
            }

            (double childLeast, double childMost) = style.Display == PageDisplay.Table ? MeasureTable(child) : MeasureWidth(child);
            double outside = style.Margin.Width + style.Padding.Width + style.Border.Width;
            least = Math.Max(least, childLeast + outside);
            if (style.Display == PageDisplay.Inline)
            {
                line += childMost + outside;
            }
            else
            {
                EndLine();
                line = childMost + outside;
                EndLine();
            }
        }

        EndLine();
        return _widths[node] = (least, Math.Max(least, most));

        void EndLine()
        {
            most = Math.Max(most, line);
            line = 0;
        }
    }

    private (double Least, double Most) MeasureTable(HtmlNode table)
    {
        double least = 0;
        double most = 0;
        foreach (TableRow row in TableGrid.Create(table).Rows)
        {
            double rowLeast = 0;
            double rowMost = 0;
            foreach (TableCell cell in row.Cells)
            {
                (double cellLeast, double cellMost) = MeasureWidth(cell.Element);
                double outside = cell.Element.Style!.Padding.Width + cell.Element.Style.Border.Width;
                rowLeast += cellLeast + outside;
                rowMost += cellMost + outside;
            }

            least = Math.Max(least, rowLeast);
            most = Math.Max(most, rowMost);
        }

        return (least, most);
    }
}
