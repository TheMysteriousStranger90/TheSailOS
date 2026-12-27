namespace TheSailOS.Core.Applications.Sheets;

/// <summary>Why a formula has no result.</summary>
public enum SheetError
{
    /// <summary>It is not written correctly.</summary>
    Syntax,

    /// <summary>A function is unknown.</summary>
    Name,

    /// <summary>A cell outside of the sheet.</summary>
    Reference,

    /// <summary>A text where a number is needed.</summary>
    Value,
    DivisionByZero,

    /// <summary>The result is no number, for example the root of -1.</summary>
    Number,

    /// <summary>The cell needs its own result.</summary>
    Cycle,
}
