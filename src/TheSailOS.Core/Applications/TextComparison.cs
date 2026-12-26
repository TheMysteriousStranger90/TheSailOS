namespace TheSailOS.Core.Applications;

/// <summary>Finds out which lines were removed and which were added between two texts.</summary>
public static class TextComparison
{
    /// <summary>
    /// The search needs memory for the square of the number of differences. With more of them the texts have little in
    /// common, and everything between the first and the last difference counts as replaced.
    /// </summary>
    private const int MaximumDifferences = 1000;

    public static IReadOnlyList<ComparedLine> Compare(string oldText, string newText)
    {
        string[] old = Split(oldText);
        string[] current = Split(newText);

        int start = 0;
        while (start < old.Length && start < current.Length && old[start] == current[start])
        {
            start++;
        }

        int end = 0;
        while (end < old.Length - start && end < current.Length - start && old[^(end + 1)] == current[^(end + 1)])
        {
            end++;
        }

        var lines = new List<ComparedLine>(Math.Max(old.Length, current.Length));
        for (int i = 0; i < start; i++)
        {
            lines.Add(new ComparedLine(LineState.Same, i + 1, i + 1, old[i]));
        }

        CompareMiddle(old, current, start, old.Length - end, current.Length - end, lines);
        for (int i = end; i > 0; i--)
        {
            lines.Add(new ComparedLine(LineState.Same, old.Length - i + 1, current.Length - i + 1, old[^i]));
        }

        return lines;
    }

    /// <summary>Leaves out what is the same, except for some lines around each difference.</summary>
    public static IReadOnlyList<ComparedLine> Shorten(IReadOnlyList<ComparedLine> lines, int context)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var result = new List<ComparedLine>();
        int position = 0;
        while (position < lines.Count)
        {
            int next = position;
            while (next < lines.Count && lines[next].State == LineState.Same)
            {
                next++;
            }

            int before = position == 0 ? 0 : context;
            int after = next == lines.Count ? 0 : context;
            int skipped = next - position - before - after;
            if (skipped > 1)
            {
                Add(position, position + before);
                result.Add(new ComparedLine(LineState.Skipped, skipped, 0, ""));
                Add(next - after, next);
            }
            else
            {
                Add(position, next);
            }

            position = next;
            while (position < lines.Count && lines[position].State != LineState.Same)
            {
                result.Add(lines[position++]);
            }
        }

        return result;

        void Add(int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                result.Add(lines[i]);
            }
        }
    }

    private static string[] Split(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        return lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    /// <summary>The algorithm of Myers: the shortest way from one text to the other.</summary>
    private static void CompareMiddle(string[] old, string[] current, int start, int oldEnd, int newEnd, List<ComparedLine> lines)
    {
        int oldCount = oldEnd - start;
        int newCount = newEnd - start;
        int limit = Math.Min(oldCount + newCount, MaximumDifferences);

        // reached[k + limit + 1]: how far one gets in the old text on the diagonal k, old - new, with so many differences.
        int[] reached = new int[(2 * limit) + 3];
        var history = new List<int[]>();
        for (int differences = 0; differences <= limit; differences++)
        {
            history.Add(reached[(limit + 1 - differences)..(limit + 2 + differences)]);
            for (int diagonal = -differences; diagonal <= differences; diagonal += 2)
            {
                int index = diagonal + limit + 1;
                int x = diagonal == -differences || (diagonal != differences && reached[index - 1] < reached[index + 1])
                    ? reached[index + 1]
                    : reached[index - 1] + 1;
                while (x < oldCount && x - diagonal < newCount && old[start + x] == current[start + x - diagonal])
                {
                    x++;
                }

                reached[index] = x;
                if (x >= oldCount && x - diagonal >= newCount)
                {
                    AddWay(old, current, start, oldCount, newCount, history, lines);
                    return;
                }
            }
        }

        for (int i = start; i < oldEnd; i++)
        {
            lines.Add(new ComparedLine(LineState.Removed, i + 1, 0, old[i]));
        }

        for (int i = start; i < newEnd; i++)
        {
            lines.Add(new ComparedLine(LineState.Added, 0, i + 1, current[i]));
        }
    }

    /// <summary>Goes the way back from the end and writes it down in the right order.</summary>
    /// <param name="old">The old text.</param>
    /// <param name="current">The new text.</param>
    /// <param name="start">The first line that was compared.</param>
    /// <param name="x">The place in the old text.</param>
    /// <param name="y">The place in the new text.</param>
    /// <param name="history">For each number of differences what was reached before, diagonals from -n to n.</param>
    /// <param name="lines">The result.</param>
    private static void AddWay(string[] old, string[] current, int start, int x, int y, List<int[]> history, List<ComparedLine> lines)
    {
        int first = lines.Count;
        for (int differences = history.Count - 1; differences >= 0; differences--)
        {
            int[] reached = history[differences];
            int diagonal = x - y;
            bool isAdded = diagonal == -differences || (diagonal != differences && At(diagonal - 1) < At(diagonal + 1));
            int previousX = differences == 0 ? 0 : isAdded ? At(diagonal + 1) : At(diagonal - 1);
            int previousY = differences == 0 ? 0 : previousX - (isAdded ? diagonal + 1 : diagonal - 1);
            while (x > previousX && y > previousY)
            {
                lines.Add(new ComparedLine(LineState.Same, start + x, start + y, old[start + x - 1]));
                x--;
                y--;
            }

            if (y > previousY)
            {
                lines.Add(new ComparedLine(LineState.Added, 0, start + y, current[start + y - 1]));
                y--;
            }
            else if (x > previousX)
            {
                lines.Add(new ComparedLine(LineState.Removed, start + x, 0, old[start + x - 1]));
                x--;
            }

            int At(int wanted) => Math.Abs(wanted) <= differences ? reached[wanted + differences] : 0;
        }

        lines.Reverse(first, lines.Count - first);
    }
}
