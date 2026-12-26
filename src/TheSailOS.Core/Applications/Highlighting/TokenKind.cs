namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>What a part of a text is. Everything else has the usual colour.</summary>
public enum TokenKind
{
    Keyword,

    /// <summary>A variable, an attribute, or the name of a setting.</summary>
    Name,

    /// <summary>Text between quotes, or a value.</summary>
    Quoted,
    Number,
    Comment,

    /// <summary>A heading or a section.</summary>
    Heading,
}
