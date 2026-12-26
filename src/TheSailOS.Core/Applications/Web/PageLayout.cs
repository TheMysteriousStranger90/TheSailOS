namespace TheSailOS.Core.Applications.Web;

/// <summary>A page for a certain width: where everything stands.</summary>
public sealed class PageLayout
{
    /// <summary>What can be seen is found by looking at a few strips instead of the whole page.</summary>
    private const double StripHeight = 400;

    private readonly PageFragment[] _fragments;
    private readonly List<int>[] _strips;
    private readonly IReadOnlyDictionary<string, double> _places;

    internal PageLayout(double width, double height, IReadOnlyList<PageFragment> fragments, IReadOnlyList<string> links, IReadOnlyDictionary<string, double> places)
    {
        Width = width;
        Height = height;
        Links = links;
        _places = places;
        _fragments = [.. fragments];
        _strips = [.. Enumerable.Range(0, (int)(height / StripHeight) + 1).Select(static _ => new List<int>())];
        for (int i = 0; i < _fragments.Length; i++)
        {
            PageFragment fragment = _fragments[i];
            int last = GetStrip(fragment.Y + fragment.Height);
            for (int strip = GetStrip(fragment.Y); strip <= last; strip++)
            {
                _strips[strip].Add(i);
            }
        }
    }

    public double Width { get; }

    public double Height { get; }

    /// <summary>Everything in the order in which it is drawn.</summary>
    public IReadOnlyList<PageFragment> Fragments => _fragments;

    /// <summary>Where the links lead, as it stands in the page.</summary>
    public IReadOnlyList<string> Links { get; }

    /// <summary>What can be seen between two heights, in the order in which it is drawn.</summary>
    public IEnumerable<PageFragment> GetVisible(double top, double bottom)
    {
        int first = GetStrip(top);
        int last = GetStrip(bottom);
        IEnumerable<int> found = first == last ? _strips[first] : _strips[first..(last + 1)].SelectMany(static strip => strip).Distinct().Order();
        return found.Select(index => _fragments[index]).Where(fragment => fragment.Y < bottom && fragment.Y + fragment.Height > top);
    }

    /// <summary>The link at a place, or -1.</summary>
    public int FindLink(double x, double y) => GetVisible(y, y + 1).LastOrDefault(fragment => fragment.Link >= 0 && fragment.Contains(x, y))?.Link ?? -1;

    /// <summary>Where something with a name is, for addresses such as <c>page.html#chapter</c>.</summary>
    public double? FindPlace(string name) => _places.TryGetValue(name, out double place) ? place : null;

    /// <summary>Finds a text. It may go over the end of a line.</summary>
    /// <returns>For each hit the pieces of text it is made of.</returns>
    public IReadOnlyList<IReadOnlyList<PageMatch>> Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        const int MaximumHits = 1000;
        string wanted = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (wanted.Length == 0)
        {
            return [];
        }

        // All text in one row, with a space where a line begins.
        var all = new global::System.Text.StringBuilder();
        var starts = new List<(int Start, PageFragment Fragment)>();
        foreach (PageFragment fragment in _fragments)
        {
            if (fragment is { Text: { } part, Style: not null })
            {
                if (fragment.BeginsLine && all.Length > 0 && all[^1] != ' ')
                {
                    all.Append(' ');
                }

                starts.Add((all.Length, fragment));
                all.Append(part);
            }
        }

        string row = all.ToString();
        var hits = new List<IReadOnlyList<PageMatch>>();
        int first = 0;
        for (int hit = row.IndexOf(wanted, StringComparison.OrdinalIgnoreCase); hit >= 0 && hits.Count < MaximumHits; hit = row.IndexOf(wanted, hit + wanted.Length, StringComparison.OrdinalIgnoreCase))
        {
            int end = hit + wanted.Length;
            while (first + 1 < starts.Count && starts[first + 1].Start <= hit)
            {
                first++;
            }

            var pieces = new List<PageMatch>();
            for (int i = first; i < starts.Count && starts[i].Start < end; i++)
            {
                (int start, PageFragment fragment) = starts[i];
                int from = Math.Max(0, hit - start);
                int to = Math.Min(fragment.Text!.Length, end - start);
                if (to > from)
                {
                    pieces.Add(new PageMatch(fragment, from, to - from));
                }
            }

            hits.Add(pieces);
        }

        return hits;
    }

    /// <summary>The text of the page, line by line.</summary>
    public string GetText()
    {
        var text = new global::System.Text.StringBuilder();
        foreach (PageFragment fragment in _fragments)
        {
            if (fragment is { Text: { } part, Style: not null })
            {
                text.Append(fragment.BeginsLine && text.Length > 0 ? "\n" : "").Append(part);
            }
        }

        return text.ToString();
    }

    private int GetStrip(double y) => Math.Clamp((int)(y / StripHeight), 0, _strips.Length - 1);
}
