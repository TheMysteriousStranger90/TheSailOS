namespace TheSailOS.Core.Storage;

public enum PartitionUse
{
    Other,
    RunningSystem,

    /// <summary>A TheSailOS that is not the running one.</summary>
    AnotherSystem,
}
