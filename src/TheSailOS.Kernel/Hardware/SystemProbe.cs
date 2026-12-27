using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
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

    public IReadOnlyList<DeviceEntry> GetDevices()
    {
        var devices = new List<DeviceEntry>();
        for (int index = 0; index < DriverDiagnostics.NodeCount; index++)
        {
            // One that was pulled out stays in the list of the kernel.
            if (DriverDiagnostics.TryGetNode(index, out DeviceNodeInfo node) && node.State != DeviceNodeState.Retracted)
            {
                devices.Add(Describe(index, node));
            }
        }

        return devices;
    }

    private static DeviceEntry Describe(int index, DeviceNodeInfo node)
    {
        DeviceKind kind = DeviceEntry.Classify(node.BusName, node.Description);
        if (node.State == DeviceNodeState.Bound)
        {
            return new DeviceEntry(node.Path, node.Description, kind, DeviceState.Works, node.DriverName);
        }

        // The last driver that was asked is the one that fits least, so the first one has more to say.
        bool isRefused = DriverDiagnostics.TryGetOffer(index, 0, out DeviceOfferInfo offer);
        if (kind == DeviceKind.Display && DisplayManager.Primary is { IsFirmware: true })
        {
            // Without a driver the picture still comes from the graphics card, as the firmware has set it up.
            return new DeviceEntry(node.Path, node.Description, kind, DeviceState.Works, "firmware", isRefused ? offer.Reason : null);
        }

        return isRefused
            ? new DeviceEntry(node.Path, node.Description, kind, DeviceState.Refused, offer.DriverName, offer.Reason)
            : new DeviceEntry(node.Path, node.Description, kind, DeviceState.NoDriver);
    }

    private static TimeSpan ToTimeSpan(ulong nanoseconds) => TimeSpan.FromTicks((long)(nanoseconds / NanosecondsPerTick));
}
