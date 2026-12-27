namespace TheSailOS.Core.Packages.Ui;

/// <summary>What a package can put into its window.</summary>
public enum AppElementKind
{
    /// <summary>Its children stand below each other.</summary>
    Column,

    /// <summary>Its children stand next to each other.</summary>
    Row,
    Text,
    Button,

    /// <summary>A field to type in.</summary>
    Input,
    Check,

    /// <summary>A list of which one is chosen.</summary>
    Choice,
    Progress,

    /// <summary>The package draws it itself.</summary>
    Canvas,

    /// <summary>Takes the room that is left.</summary>
    Space,

    /// <summary>A line between two parts.</summary>
    Line,
}
