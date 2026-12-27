namespace TheSailOS.Core.Applications.Sheets;

internal enum FormulaTokenKind
{
    Number,
    Text,

    /// <summary>The name of a function, or TRUE and FALSE.</summary>
    Name,

    /// <summary>A cell.</summary>
    Cell,

    /// <summary>An operator, a parenthesis or a separator.</summary>
    Sign,
    End,
}
