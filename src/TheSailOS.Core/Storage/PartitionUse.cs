namespace TheSailOS.Core.Storage;

public enum PartitionUse
{
    Other,
    RunningSystem,

    /// <summary>What a computer starts from: the boot loader and the kernel.</summary>
    Boot,

    /// <summary>A TheSailOS that is not the running one.</summary>
    AnotherSystem,
}
