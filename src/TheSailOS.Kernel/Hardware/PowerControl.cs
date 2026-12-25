using Cosmos.Kernel.System;
using TheSailOS.Core;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Hardware;

internal sealed class PowerControl(SailSystem system) : IPowerControl
{
    public void Shutdown()
    {
        SystemDisk.Close(system);
        SerialLog.WriteLine("shutting down");
        Power.Shutdown();
    }

    public void Restart()
    {
        SystemDisk.Close(system);
        SerialLog.WriteLine("rebooting");
        Power.Reboot();
    }
}
