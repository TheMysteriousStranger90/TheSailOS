namespace TheSailOS.Core.Applications.Web;

/// <summary>Says which elements a rule is for, such as <c>ul.menu > li a[href]</c>.</summary>
internal sealed class CssSelector
{
    /// <summary>The search for a match is recursive.</summary>
    private const int MaximumParts = 12;

    private readonly Part[] _parts;

    /// <summary>What has to be around an element, see <see cref="HtmlNode.Surroundings"/>.</summary>
    private readonly ulong _surroundings;

    private CssSelector(Part[] parts)
    {
        _parts = parts;
        Weight = parts.Sum(static part => part.Conditions.Sum(static condition => condition.Kind switch
        {
            ConditionKind.Id => 1 << 16,
            ConditionKind.Element => 1,
            _ => 1 << 8,
        }));

        Condition[] last = parts[^1].Conditions;
        Key = Find(ConditionKind.Id, "#") ?? Find(ConditionKind.Class, ".") ?? Find(ConditionKind.Element, "") ?? "";

        // Everything left of a space or of ">" is around the element, but what is left of "+" or "~" stands beside it.
        for (int i = parts.Length - 1; i > 0; i--)
        {
            if (parts[i].Relation is ' ' or '>')
            {
                foreach (Condition condition in parts[i - 1].Conditions)
                {
                    _surroundings |= condition.Kind switch
                    {
                        ConditionKind.Element => HtmlNode.GetBit("", condition.Name),
                        ConditionKind.Class => HtmlNode.GetBit(".", condition.Name),
                        ConditionKind.Id => HtmlNode.GetBit("#", condition.Name),
                        _ => 0,
                    };
                }
            }
        }

        string? Find(ConditionKind kind, string mark) => Array.Find(last, condition => condition.Kind == kind) is { } found ? mark + found.Name : null;
    }

    /// <summary>How exact it is: names count more than classes, classes more than elements.</summary>
    public int Weight { get; }

    /// <summary>What every element it is for has: <c>#name</c>, <c>.class</c>, <c>element</c>, or empty.</summary>
    public string Key { get; }

    /// <returns><see langword="null"/> if it asks for something that is not known here, or that never happens without a mouse.</returns>
    public static CssSelector? Parse(string text)
    {
        var parts = new List<Part>();
        var conditions = new List<Condition>();
        char relation = ' ';
        int position = 0;
        text = text.Trim();
        while (position < text.Length)
        {
            char character = text[position];
            if (char.IsWhiteSpace(character) || character is '>' or '+' or '~')
            {
                char next = ' ';
                while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] is '>' or '+' or '~'))
                {
                    next = char.IsWhiteSpace(text[position]) ? next : text[position];
                    position++;
                }

                if (conditions.Count == 0)
                {
                    return null;
                }

                parts.Add(new Part(relation, [.. conditions]));
                conditions.Clear();
                relation = next;
                continue;
            }

            if (ReadCondition(text, ref position) is not { } condition)
            {
                return null;
            }

            if (condition.Kind != ConditionKind.Any)
            {
                conditions.Add(condition);
            }
            else if (conditions.Count == 0)
            {
                conditions.Add(condition);
            }
        }

        if (conditions.Count == 0 || parts.Count >= MaximumParts)
        {
            return null;
        }

        parts.Add(new Part(relation, [.. conditions]));
        return new CssSelector([.. parts]);
    }

    public bool Matches(HtmlNode node) => (_surroundings & ~node.Surroundings) == 0 && Matches(node, _parts.Length - 1);

    private static Condition? ReadCondition(string text, ref int position)
    {
        char mark = text[position];
        switch (mark)
        {
            case '*':
                position++;
                return new Condition(ConditionKind.Any, "");
            case '#' or '.':
                position++;
                string name = ReadName(text, ref position);
                return name.Length > 0 ? new Condition(mark == '#' ? ConditionKind.Id : ConditionKind.Class, name) : null;
            case '[':
                return ReadAttribute(text, ref position);
            case ':':
                return ReadPseudo(text, ref position);
            default:
#pragma warning disable CA1308 // The names of HTML have small letters.
                string element = ReadName(text, ref position).ToLowerInvariant();
#pragma warning restore CA1308
                return element.Length > 0 ? new Condition(ConditionKind.Element, element) : null;
        }
    }

    private static string ReadName(string text, ref int position)
    {
        int start = position;
        while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] is '-' or '_' or '\\' || text[position] > 127))
        {
            // Names of tools like Tailwind contain characters that are marked, such as sm\:flex.
            position += text[position] == '\\' ? 2 : 1;
        }

        position = Math.Min(position, text.Length);
        return text[start..position].Replace("\\", "", StringComparison.Ordinal);
    }

    private static Condition? ReadAttribute(string text, ref int position)
    {
        int end = text.IndexOf(']', position);
        if (end < 0)
        {
            return null;
        }

        string inner = text[(position + 1)..end];
        position = end + 1;
        int equals = inner.IndexOf('=', StringComparison.Ordinal);
        if (equals < 0)
        {
            return new Condition(ConditionKind.Attribute, inner.Trim());
        }

        char kind = equals > 0 && inner[equals - 1] is '~' or '^' or '$' or '*' or '|' ? inner[equals - 1] : '=';
        string name = inner[..(kind == '=' ? equals : equals - 1)].Trim();
        string value = inner[(equals + 1)..].Trim();
        if (value.EndsWith(" i", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^2].TrimEnd();
        }

        return new Condition(ConditionKind.Attribute, name) { Comparison = kind, Value = value.Trim('"', '\'') };
    }

    private static Condition? ReadPseudo(string text, ref int position)
    {
        position++;
        if (position < text.Length && text[position] == ':')
        {
            return null;
        }

        string name = ReadName(text, ref position);
        string argument = "";
        if (position < text.Length && text[position] == '(')
        {
            int end = text.IndexOf(')', position);
            if (end < 0)
            {
                return null;
            }

            argument = text[(position + 1)..end];
            position = end + 1;
        }

        return name switch
        {
            "link" or "any-link" => new Condition(ConditionKind.Attribute, "href"),
            "root" => new Condition(ConditionKind.Element, "html"),
            "first-child" => new Condition(ConditionKind.First, ""),
            "last-child" => new Condition(ConditionKind.Last, ""),
            "not" when Parse(argument) is { _parts: [var inner] } => new Condition(ConditionKind.Not, "") { Inner = inner.Conditions },
            "is" or "where" when Parse(argument) is { _parts: [{ Conditions: [var only] }] } => only,
            _ => null,
        };
    }

    private bool Matches(HtmlNode node, int index)
    {
        Part part = _parts[index];
        foreach (Condition condition in part.Conditions)
        {
            if (!condition.Matches(node))
            {
                return false;
            }
        }

        if (index == 0)
        {
            return true;
        }

        switch (part.Relation)
        {
            case '>':
                return node.Parent is { } parent && Matches(parent, index - 1);
            case '+':
                return GetPrevious(node) is { } previous && Matches(previous, index - 1);
            case '~':
                for (HtmlNode? before = GetPrevious(node); before is not null; before = GetPrevious(before))
                {
                    if (Matches(before, index - 1))
                    {
                        return true;
                    }
                }

                return false;
            default:
                for (HtmlNode? above = node.Parent; above is not null; above = above.Parent)
                {
                    if (Matches(above, index - 1))
                    {
                        return true;
                    }
                }

                return false;
        }
    }

    private static HtmlNode? GetPrevious(HtmlNode node)
    {
        for (int i = node.Index - 1; i >= 0 && node.Parent is { } parent; i--)
        {
            if (!parent.Children[i].IsText)
            {
                return parent.Children[i];
            }
        }

        return null;
    }

    private enum ConditionKind
    {
        Any,
        Element,
        Id,
        Class,
        Attribute,
        First,
        Last,
        Not,
    }

    /// <param name="Relation">How the part before stands to this one: a space for anywhere above.</param>
    /// <param name="Conditions">What one element has to be.</param>
    private sealed record Part(char Relation, Condition[] Conditions);

    private sealed record Condition(ConditionKind Kind, string Name)
    {
        /// <summary>How an attribute is compared, or 0 if it only has to be there.</summary>
        public char Comparison { get; init; }

        public string Value { get; init; } = "";

        public Condition[] Inner { get; init; } = [];

        public bool Matches(HtmlNode node) => Kind switch
        {
            ConditionKind.Any => true,
            ConditionKind.Element => node.Name == Name,
            ConditionKind.Id => node["id"] == Name,
            ConditionKind.Class => Array.IndexOf(node.ClassNames, Name) >= 0,
            ConditionKind.Attribute => node[Name] is { } value && Compare(value),
            ConditionKind.First => GetPrevious(node) is null,
            ConditionKind.Last => node.Parent is { } parent && !parent.Children.Skip(node.Index + 1).Any(static other => !other.IsText),
            _ => !Array.TrueForAll(Inner, condition => condition.Matches(node)),
        };

        private bool Compare(string value) => Comparison switch
        {
            '=' => value == Value,
            '~' => value.Split(' ').Contains(Value),
            '^' => Value.Length > 0 && value.StartsWith(Value, StringComparison.Ordinal),
            '$' => Value.Length > 0 && value.EndsWith(Value, StringComparison.Ordinal),
            '*' => Value.Length > 0 && value.Contains(Value, StringComparison.Ordinal),
            '|' => value == Value || value.StartsWith(Value + "-", StringComparison.Ordinal),
            _ => true,
        };
    }
}
