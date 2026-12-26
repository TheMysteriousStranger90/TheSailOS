namespace TheSailOS.Core.History;

/// <summary>Why a step was made.</summary>
public enum StepKind
{
    Normal,

    /// <summary>It took back the step it refers to.</summary>
    Undo,

    /// <summary>It took back an undo.</summary>
    Redo,

    /// <summary>Something was brought back from the past.</summary>
    Restore,
}
