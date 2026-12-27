namespace TheSailOS.Core.Applications.Web;

/// <summary>What a field of a form is.</summary>
public enum PageControlKind
{
    /// <summary>One line of text.</summary>
    Line,

    /// <summary>One line that nobody should read over the shoulder.</summary>
    Password,

    /// <summary>Several lines.</summary>
    Text,

    /// <summary>A box that is checked or not.</summary>
    Box,

    /// <summary>One of several circles with the same name.</summary>
    Choice,

    /// <summary>A list to choose from.</summary>
    List,

    Button,
}
