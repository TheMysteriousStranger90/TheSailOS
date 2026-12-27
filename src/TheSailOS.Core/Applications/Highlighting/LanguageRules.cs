namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>What <see cref="CodeHighlighter"/> has to know about a language.</summary>
internal sealed record LanguageRules
{
    public required IReadOnlyCollection<string> Keywords { get; init; }

    public string? LineComment { get; init; }

    public (string Start, string End)? BlockComment { get; init; }

    /// <summary>The characters around strings. A string ends with its line at the latest.</summary>
    public string Quotes { get; init; } = "";

    /// <summary>What stands before the name of a variable.</summary>
    public char? VariableMark { get; init; }

    /// <summary>What stands before a colon is a name and not a string.</summary>
    public bool ColonMakesName { get; init; }
}
