namespace TheSailOS.Core.Processes;

/// <summary>What only the kernel knows about threads and processors.</summary>
public interface ISystemProbe
{
    int ProcessorCount { get; }

    /// <summary>The time all processors have spent on threads other than the idle ones.</summary>
    TimeSpan BusyTime { get; }

    TimeSpan Uptime { get; }

    /// <summary>In bytes.</summary>
    long TotalMemory { get; }

    /// <summary>In bytes. The collector may be able to make more.</summary>
    long FreeMemory { get; }

    /// <summary>The number the scheduler gives to the calling thread.</summary>
    uint CurrentThreadId { get; }

    /// <returns>The processor time of a thread, or <see langword="null"/> if it has ended.</returns>
    TimeSpan? GetProcessorTime(uint threadId);

    /// <summary>The hardware as it is now, also what has been plugged in since the start.</summary>
    IReadOnlyList<DeviceEntry> GetDevices();
}
