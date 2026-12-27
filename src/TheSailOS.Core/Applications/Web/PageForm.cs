using System.Globalization;
using System.Text.RegularExpressions;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web;

/// <summary>The rules for forms: what a field is, what stands in it, and what is sent.</summary>
public static class PageForm
{
    private const int MaximumLabel = 80;

    public static PageControlKind GetKind(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Name switch
        {
            "textarea" => PageControlKind.Text,
            "select" => PageControlKind.List,
            "button" => PageControlKind.Button,
            _ => GetInputType(node) switch
            {
                "checkbox" => PageControlKind.Box,
                "radio" => PageControlKind.Choice,
                "submit" or "button" or "reset" or "image" or "file" => PageControlKind.Button,
                "password" => PageControlKind.Password,
                _ => PageControlKind.Line,
            },
        };
    }

    public static bool IsDisabled(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        // Files cannot be sent yet, so nobody should think that they were.
        return node["disabled"] is not null || node.FindAround("fieldset")?["disabled"] is not null || (node.Name == "input" && GetInputType(node) == "file");
    }

    /// <summary>What stands on a button or in a list.</summary>
    public static string GetLabel(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        string label = node.Name != "input" ? OneLine(node.InnerText)
            : node["value"] ?? GetInputType(node) switch { "submit" or "image" => node["alt"] ?? "OK", "reset" => "×", "file" => "…", _ => "" };
        if (label.Length == 0)
        {
            // Often there is only a picture on it.
            label = node["aria-label"] ?? node["title"] ?? node.Find("img")?["alt"] ?? "•";
        }

        return label.Length > MaximumLabel ? label[..MaximumLabel] + "…" : label;
    }

    public static IReadOnlyList<HtmlNode> GetOptions(HtmlNode list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return [.. list.Descendants.Where(static node => node.Name == "option")];
    }

    /// <summary>What stands in a field now, or what an option means.</summary>
    public static string GetValue(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        switch (node.Name)
        {
            case "textarea":
                return node.Value ?? node.InnerText;
            case "option":
                return node["value"] ?? OneLine(node.InnerText);
            case "select":
                return GetOptions(node).FirstOrDefault(IsChosen) is { } chosen ? GetValue(chosen) : "";
            default:
                return node.Value ?? node["value"] ?? (GetKind(node) is PageControlKind.Box or PageControlKind.Choice ? "on" : "");
        }
    }

    /// <summary>Whether a box is checked, or an option chosen.</summary>
    public static bool IsChosen(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Name != "option")
        {
            return node.IsChosen ?? node["checked"] is not null;
        }

        if (node.FindAround("select") is not { } list || list["multiple"] is not null)
        {
            return node.IsChosen ?? node["selected"] is not null;
        }

        // One is always chosen: the last one that was asked for, or else the first.
        IReadOnlyList<HtmlNode> all = GetOptions(list);
        HtmlNode? chosen = all.LastOrDefault(static option => option.IsChosen == true)
            ?? (all.Any(static option => option.IsChosen is not null) ? null : all.LastOrDefault(static option => option["selected"] is not null))
            ?? all.FirstOrDefault(static option => option["disabled"] is null) ?? (all.Count > 0 ? all[0] : null);
        return node == chosen;
    }

    /// <summary>Checks a box, or chooses one of several. The others of the same name are let go.</summary>
    public static void Choose(HtmlNode node, bool isChosen)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Name == "option" && node.FindAround("select") is { } list && list["multiple"] is null)
        {
            foreach (HtmlNode option in GetOptions(list))
            {
                option.IsChosen = isChosen && option == node;
            }

            return;
        }

        if (isChosen && node.Name == "input" && GetKind(node) == PageControlKind.Choice && node["name"] is { Length: > 0 } name)
        {
            HtmlNode? form = FindForm(node);
            foreach (HtmlNode other in GetRoot(node).Descendants.Where(other => other.Name == "input" && other["name"] == name && GetKind(other) == PageControlKind.Choice && FindForm(other) == form))
            {
                other.IsChosen = false;
            }
        }

        node.IsChosen = isChosen;
    }

    /// <summary>Whether what stands in a field is what the page asks for.</summary>
    public static bool IsValid(HtmlNode field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (IsDisabled(field) || field["readonly"] is not null)
        {
            return true;
        }

        PageControlKind kind = GetKind(field);
        bool isRequired = field["required"] is not null;
        switch (kind)
        {
            case PageControlKind.Button:
                return true;
            case PageControlKind.Box:
                return !isRequired || IsChosen(field);
            case PageControlKind.Choice:
                HtmlNode? form = FindForm(field);
                return !isRequired || GetRoot(field).Descendants.Any(node =>
                    node.Name == "input" && node["name"] == field["name"] && GetKind(node) == PageControlKind.Choice && IsChosen(node) && FindForm(node) == form);
        }

        string value = GetValue(field);
        if (value.Length == 0)
        {
            return !isRequired;
        }

        if (int.TryParse(field["minlength"], NumberStyles.None, CultureInfo.InvariantCulture, out int least) && value.Length < least)
        {
            return false;
        }

        return kind != PageControlKind.Line || (GetInputType(field) switch
        {
            "email" => value.IndexOf('@', StringComparison.Ordinal) is > 0 and var at && at < value.Length - 1 && !value.Any(char.IsWhiteSpace),
            "url" => Uri.TryCreate(value, UriKind.Absolute, out _),
            "number" or "range" => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                && (ReadNumber(field["min"]) is not { } min || number >= min) && (ReadNumber(field["max"]) is not { } max || number <= max),
            _ => true,
        } && FitsPattern(field["pattern"], value));

        static double? ReadNumber(string? text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : null;
    }

    /// <summary>The form a field belongs to. It may name one that is not around it.</summary>
    public static HtmlNode? FindForm(HtmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node["form"] is { Length: > 0 } id && node.IsElement ? GetRoot(node).Descendants.FirstOrDefault(other => other.Name == "form" && other["id"] == id) : node.FindAround("form");
    }

    /// <summary>The field a label is for.</summary>
    public static HtmlNode? FindLabelled(HtmlNode label)
    {
        ArgumentNullException.ThrowIfNull(label);
        return label["for"] is { Length: > 0 } id
            ? GetRoot(label).Descendants.FirstOrDefault(node => node["id"] == id)
            : label.Descendants.FirstOrDefault(static node => node.Name is "input" or "select" or "textarea" or "button" && GetInputType(node) != "hidden");
    }

    /// <summary>All fields of a form, in the order of the page.</summary>
    public static IEnumerable<HtmlNode> GetFields(HtmlNode form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return GetRoot(form).Descendants.Where(node => node.Name is "input" or "select" or "textarea" or "button" && FindForm(node) == form);
    }

    /// <summary>What a form sends: the name and the contents of each field that has both.</summary>
    /// <param name="form">The form.</param>
    /// <param name="button">The button that was pressed, or <see langword="null"/>. The others are not sent.</param>
    public static IReadOnlyList<KeyValuePair<string, string>> Collect(HtmlNode form, HtmlNode? button)
    {
        var result = new List<KeyValuePair<string, string>>();
        foreach (HtmlNode field in GetFields(form))
        {
            if (field["name"] is not { Length: > 0 } name || IsDisabled(field))
            {
                continue;
            }

            switch (GetKind(field))
            {
                case PageControlKind.Button when field != button:
                case PageControlKind.Box or PageControlKind.Choice when !IsChosen(field):
                    break;
                case PageControlKind.List:
                    result.AddRange(GetOptions(field).Where(static option => IsChosen(option) && option["disabled"] is null).Select(option => KeyValuePair.Create(name, GetValue(option))));
                    break;
                default:
                    // The standard wants line breaks as Windows has them.
                    result.Add(KeyValuePair.Create(name, GetValue(field).ReplaceLineEndings("\r\n")));
                    break;
            }
        }

        return result;
    }

    /// <summary>What has to be asked from the server when a form is sent.</summary>
    /// <param name="page">Its page.</param>
    /// <param name="form">The form.</param>
    /// <param name="button">The button that was pressed. It may lead somewhere else than the form.</param>
    /// <returns><see langword="null"/> if it leads nowhere this system can go.</returns>
    public static PageRequest? CreateRequest(WebPage page, HtmlNode form, HtmlNode? button)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(form);

        string action = button?["formaction"] ?? form["action"] ?? "";
        if (!WebAddress.TryResolve(action.Trim().Length == 0 ? page.Address : page.BaseAddress, action, out Uri? address))
        {
            return null;
        }

        string text = Encode(Collect(form, button));
        bool isNewTab = (button?["formtarget"] ?? form["target"]) == "_blank";
        if (string.Equals(button?["formmethod"] ?? form["method"], "post", StringComparison.OrdinalIgnoreCase))
        {
            return new PageRequest(PageRequestKind.Go) { Address = WebAddress.WithoutFragment(address), Body = text, IsNewTab = isNewTab };
        }

        return Uri.TryCreate(address.GetLeftPart(UriPartial.Path) + "?" + text, UriKind.Absolute, out Uri? complete)
            ? new PageRequest(PageRequestKind.Go) { Address = complete, IsNewTab = isNewTab }
            : null;
    }

    /// <summary>The way forms are written: <c>name=value&amp;other=value</c>.</summary>
    public static string Encode(IEnumerable<KeyValuePair<string, string>> fields) =>
        string.Join('&', fields.Select(static field => $"{Escape(field.Key)}={Escape(field.Value)}"));

    /// <summary>Puts everything back as the page came.</summary>
    public static void Reset(HtmlNode form)
    {
        foreach (HtmlNode field in GetFields(form))
        {
            (field.Value, field.IsChosen) = (null, null);
            foreach (HtmlNode option in GetOptions(field))
            {
                option.IsChosen = null;
            }
        }
    }

#pragma warning disable CA1308 // The names of HTML have small letters.
    internal static string GetInputType(HtmlNode node) => (node["type"] ?? (node.Name == "button" ? "submit" : "text")).Trim().ToLowerInvariant();
#pragma warning restore CA1308

    internal static HtmlNode GetRoot(HtmlNode node)
    {
        while (node.Parent is { } parent)
        {
            node = parent;
        }

        return node;
    }

    private static bool FitsPattern(string? pattern, string value)
    {
        const int MaximumPattern = 200;
        if (pattern is not { Length: > 0 and < MaximumPattern })
        {
            return true;
        }

        try
        {
            return Regex.IsMatch(value, $"^(?:{pattern})$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
        }
        catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
        {
            // The server will say what it does not like.
            return true;
        }
    }

    private static string Escape(string text)
    {
        // A half of a letter of two halves would be an error.
        string clean = text.EnumerateRunes().Aggregate(new global::System.Text.StringBuilder(text.Length), static (all, rune) => all.Append(rune.ToString())).ToString();
        return Uri.EscapeDataString(clean).Replace("%20", "+", StringComparison.Ordinal);
    }

    private static string OneLine(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
