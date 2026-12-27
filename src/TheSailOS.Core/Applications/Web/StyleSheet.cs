using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Applications.Web;

/// <summary>All rules of a page, from its style sheets and from the browser.</summary>
public sealed class StyleSheet
{
    private const int MaximumRules = 20_000;
    private const int MaximumNesting = 8;

    private static readonly FrozenDictionary<string, CssProperty> s_properties = new Dictionary<string, CssProperty>(StringComparer.OrdinalIgnoreCase)
    {
        ["color"] = CssProperty.Color,
        ["background"] = CssProperty.Background,
        ["background-color"] = CssProperty.Background,
        ["font"] = CssProperty.Font,
        ["font-size"] = CssProperty.FontSize,
        ["font-weight"] = CssProperty.FontWeight,
        ["font-style"] = CssProperty.FontStyle,
        ["font-family"] = CssProperty.FontFamily,
        ["line-height"] = CssProperty.LineHeight,
        ["text-align"] = CssProperty.TextAlign,
        ["text-decoration"] = CssProperty.TextDecoration,
        ["text-decoration-line"] = CssProperty.TextDecoration,
        ["text-transform"] = CssProperty.TextTransform,
        ["white-space"] = CssProperty.WhiteSpace,
        ["list-style"] = CssProperty.ListStyle,
        ["list-style-type"] = CssProperty.ListStyle,
        ["vertical-align"] = CssProperty.VerticalAlign,
        ["visibility"] = CssProperty.Visibility,
        ["opacity"] = CssProperty.Opacity,
        ["display"] = CssProperty.Display,
        ["flex-direction"] = CssProperty.FlexDirection,
        ["flex-flow"] = CssProperty.FlexDirection,
        ["position"] = CssProperty.Position,
        ["clip"] = CssProperty.Clip,
        ["clip-path"] = CssProperty.Clip,
        ["width"] = CssProperty.Width,
        ["max-width"] = CssProperty.MaxWidth,
        ["height"] = CssProperty.Height,
        ["left"] = CssProperty.Left,
        ["margin"] = CssProperty.Margin,
        ["margin-top"] = CssProperty.MarginTop,
        ["margin-right"] = CssProperty.MarginRight,
        ["margin-bottom"] = CssProperty.MarginBottom,
        ["margin-left"] = CssProperty.MarginLeft,
        ["margin-inline-start"] = CssProperty.MarginLeft,
        ["padding"] = CssProperty.Padding,
        ["padding-top"] = CssProperty.PaddingTop,
        ["padding-right"] = CssProperty.PaddingRight,
        ["padding-bottom"] = CssProperty.PaddingBottom,
        ["padding-left"] = CssProperty.PaddingLeft,
        ["padding-inline-start"] = CssProperty.PaddingLeft,
        ["border"] = CssProperty.Border,
        ["border-top"] = CssProperty.BorderTop,
        ["border-right"] = CssProperty.BorderRight,
        ["border-bottom"] = CssProperty.BorderBottom,
        ["border-left"] = CssProperty.BorderLeft,
        ["border-width"] = CssProperty.BorderWidth,
        ["border-style"] = CssProperty.BorderStyle,
        ["border-color"] = CssProperty.BorderColor,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>The rules by what an element must have for them, so that not every rule is compared with every element.</summary>
    private readonly Dictionary<string, List<CssRule>> _rules = [];
    private readonly Dictionary<string, string> _variables = [];
    private readonly double _width;
    private int _count;

    /// <param name="width">The width of the window. Some rules are only for narrow or wide ones.</param>
    public StyleSheet(double width) => _width = width;

    /// <summary>Whether the page itself says anything about its look.</summary>
    public bool HasOwnRules { get; private set; }

    public void Add(string text) => Add(text, isOwn: true);

    internal void AddDefaults(string text) => Add(text, isOwn: false);

    /// <summary>The rules for an element, the most important one last.</summary>
    internal List<CssRule> FindRules(HtmlNode node)
    {
        var found = new List<CssRule>();
        Add("");
        Add(node.Name);
        if (node["id"] is { } id)
        {
            Add("#" + id);
        }

        foreach (string name in node.ClassNames.Distinct())
        {
            Add("." + name);
        }

        found.Sort(static (first, second) =>
            first.IsOwn != second.IsOwn ? first.IsOwn.CompareTo(second.IsOwn)
            : first.Selector.Weight != second.Selector.Weight ? first.Selector.Weight.CompareTo(second.Selector.Weight)
            : first.Order.CompareTo(second.Order));
        return found;

        void Add(string key)
        {
            if (_rules.TryGetValue(key, out List<CssRule>? rules))
            {
                foreach (CssRule rule in rules)
                {
                    if (rule.Selector.Matches(node))
                    {
                        found.Add(rule);
                    }
                }
            }
        }
    }

    /// <summary>The declarations in a <c>style</c> attribute.</summary>
    internal static CssDeclaration[] ParseDeclarations(string text)
    {
        var result = new List<CssDeclaration>();
        foreach (string part in SplitOutside(text, ';'))
        {
            int colon = part.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            string name = part[..colon].Trim();
            string value = part[(colon + 1)..].Trim();
            bool isImportant = value.EndsWith("!important", StringComparison.OrdinalIgnoreCase);
            value = isImportant ? value[..^"!important".Length].TrimEnd() : value;
            if (s_properties.TryGetValue(name, out CssProperty property) && value.Length > 0)
            {
                result.Add(new CssDeclaration(property, value, isImportant));
            }
        }

        return [.. result];
    }

    /// <summary>Puts in the values of variables, such as <c>var(--accent, red)</c>.</summary>
    /// <returns><see langword="null"/> if one is not known.</returns>
    internal string? Resolve(string value)
    {
        const int MaximumReplacements = 20;
        for (int i = 0; i < MaximumReplacements; i++)
        {
            int start = value.LastIndexOf("var(", StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                return value;
            }

            int end = value.IndexOf(')', start);
            if (end < 0)
            {
                return null;
            }

            string inner = value[(start + 4)..end];
            int comma = inner.IndexOf(',', StringComparison.Ordinal);
            string name = (comma < 0 ? inner : inner[..comma]).Trim();
            if ((_variables.GetValueOrDefault(name) ?? (comma < 0 ? null : inner[(comma + 1)..].Trim())) is not { } replacement)
            {
                return null;
            }

            value = string.Concat(value.AsSpan(0, start), replacement, value.AsSpan(end + 1));
        }

        return null;
    }

    /// <summary>Splits at a character that stands neither in brackets nor in quotes.</summary>
    internal static IEnumerable<string> SplitOutside(string text, char separator)
    {
        int start = 0;
        int depth = 0;
        char quote = '\0';
        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (quote != '\0')
            {
                quote = character == quote ? '\0' : quote;
            }
            else if (character is '"' or '\'')
            {
                quote = character;
            }
            else if (character == '(')
            {
                depth++;
            }
            else if (character == ')')
            {
                depth--;
            }
            else if (character == separator && depth <= 0)
            {
                yield return text[start..i];
                start = i + 1;
            }
        }

        yield return text[start..];
    }

    private void Add(string text, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(text);
        string clean = WithoutComments(text);
        ReadRules(clean, 0, clean.Length, isOwn, nesting: 0);
    }

    private static string WithoutComments(string text)
    {
        if (!text.Contains("/*", StringComparison.Ordinal))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        int position = 0;
        while (text.IndexOf("/*", position, StringComparison.Ordinal) is >= 0 and var start)
        {
            result.Append(text, position, start - position).Append(' ');
            int end = text.IndexOf("*/", start + 2, StringComparison.Ordinal);
            if (end < 0)
            {
                return result.ToString();
            }

            position = end + 2;
        }

        return result.Append(text, position, text.Length - position).ToString();
    }

    private void ReadRules(string text, int position, int end, bool isOwn, int nesting)
    {
        while (position < end && _count < MaximumRules)
        {
            int open = text.IndexOf('{', position, end - position);
            int semicolon = text.IndexOf(';', position, end - position);

            // Such as @import and @charset. Imported sheets are not loaded.
            if (semicolon >= 0 && (open < 0 || semicolon < open))
            {
                position = semicolon + 1;
                continue;
            }

            if (open < 0)
            {
                return;
            }

            string head = text[position..open].Trim();
            int close = FindClose(text, open, end);
            if (!head.StartsWith('@'))
            {
                AddRule(head, text[(open + 1)..close], isOwn);
            }
            else if (nesting < MaximumNesting && IsWanted(head))
            {
                ReadRules(text, open + 1, close, isOwn, nesting + 1);
            }

            position = close + 1;
        }
    }

    private static int FindClose(string text, int open, int end)
    {
        int depth = 0;
        for (int i = open; i < end; i++)
        {
            depth += text[i] switch
            {
                '{' => 1,
                '}' => -1,
                _ => 0,
            };
            if (depth == 0)
            {
                return i;
            }
        }

        return end;
    }

    internal bool IsWanted(string head)
    {
        if (!head.StartsWith("@media", StringComparison.OrdinalIgnoreCase))
        {
            return head.StartsWith("@supports", StringComparison.OrdinalIgnoreCase) || head.StartsWith("@layer", StringComparison.OrdinalIgnoreCase);
        }

        return head["@media".Length..].Split(',').Any(IsScreen);

        bool IsScreen(string query)
        {
            foreach (string part in query.Split(" and ", StringSplitOptions.TrimEntries))
            {
                string condition = part.Trim('(', ')', ' ');
                int colon = condition.IndexOf(':', StringComparison.Ordinal);
                bool isMet = colon < 0
                    ? condition is "" or "screen" or "all" or "only screen" or "only all"
                    : condition[..colon].Trim() switch
                    {
                        "min-width" => CssLength.Parse(condition[(colon + 1)..]) is { } least && _width >= least.ToPixels(16, _width),
                        "max-width" => CssLength.Parse(condition[(colon + 1)..]) is { } most && _width <= most.ToPixels(16, _width),
                        "prefers-color-scheme" => condition[(colon + 1)..].Trim() == "light",
                        "prefers-reduced-motion" => condition[(colon + 1)..].Trim() == "reduce",
                        "hover" or "pointer" or "any-hover" => condition[(colon + 1)..].Trim() is "hover" or "fine",
                        "orientation" => condition[(colon + 1)..].Trim() == "landscape",
                        _ => false,
                    };
                if (!isMet)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private void AddRule(string selectors, string body, bool isOwn)
    {
        // Rules in rules are left out; what stands around them counts.
        while (body.IndexOf('{', StringComparison.Ordinal) is >= 0 and var open)
        {
            int start = Math.Max(body.LastIndexOf(';', open), body.LastIndexOf('}', open)) + 1;
            int close = FindClose(body, open, body.Length);
            body = string.Concat(body.AsSpan(0, start), body.AsSpan(Math.Min(close + 1, body.Length)));
        }

        string[] parts = [.. SplitOutside(selectors, ',').Select(static part => part.Trim())];
        if (body.Contains("--", StringComparison.Ordinal) && Array.Exists(parts, static part => part is ":root" or "html" or "body" or "*" or ":host"))
        {
            foreach (string declaration in SplitOutside(body, ';'))
            {
                int colon = declaration.IndexOf(':', StringComparison.Ordinal);
                if (colon > 0 && declaration[..colon].Trim() is ['-', '-', ..] name)
                {
                    _variables[name] = declaration[(colon + 1)..].Trim();
                }
            }
        }

        CssDeclaration[] declarations = ParseDeclarations(body);
        if (declarations.Length == 0)
        {
            return;
        }

        foreach (string part in parts)
        {
            if (CssSelector.Parse(part) is { IsDead: false } selector)
            {
                string key = selector.Key;
                if (!_rules.TryGetValue(key, out List<CssRule>? rules))
                {
                    _rules[key] = rules = [];
                }

                rules.Add(new CssRule(selector, declarations, _count++, isOwn));
                HasOwnRules |= isOwn;
            }
        }
    }
}
