using Cosmos.Kernel.System.Diagnostics;
using TheSailOS.Core.Processes;

namespace TheSailOS.Kernel.Hardware;

internal sealed class SystemProbe : ISystemProbe
{
    private const double NanosecondsPerTick = 100;

    public int ProcessorCount => (int)SchedulerDiagnostics.CpuCount;

    public TimeSpan BusyTime => ToTimeSpan(SchedulerDiagnostics.BusyCpuTimeNs);

    public long TotalMemory => (long)(MemoryDiagnostics.TotalPages * MemoryDiagnostics.PageSizeBytes);

    public long FreeMemory => (long)(MemoryDiagnostics.FreePages * MemoryDiagnostics.PageSizeBytes);

    public TimeSpan Uptime => TimeSpan.FromMilliseconds(Environment.TickCount64);

    /// <summary>Cosmos runs threads on the first processor only.</summary>
    public uint CurrentThreadId => SchedulerDiagnostics.TryGetCurrentThread(0, out KernelThreadInfo info) ? info.Id : 0;

    public TimeSpan? GetProcessorTime(uint threadId)
    {
        for (int slot = 0; slot < SchedulerDiagnostics.ThreadSlotCount; slot++)
        {
            if (SchedulerDiagnostics.TryGetThreadInSlot(slot, out KernelThreadInfo info) && info.Id == threadId)
            {
                return ToTimeSpan(info.TotalRuntimeNs);
            }
        }

        return null;
    }

    private static TimeSpan ToTimeSpan(ulong nanoseconds) => TimeSpan.FromTicks((long)(nanoseconds / NanosecondsPerTick));
}
