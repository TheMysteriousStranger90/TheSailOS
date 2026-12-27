namespace TheSailOS.Core.Applications;

public enum LineState
{
    Same,
    Removed,
    Added,

    /// <summary>Stands for lines that are the same and were left out.</summary>
    Skipped,
}
