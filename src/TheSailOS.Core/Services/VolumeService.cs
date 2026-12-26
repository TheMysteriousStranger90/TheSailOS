using TheSailOS.Core.Processes;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Services;

/// <summary>Notices sticks and discs that somebody puts in or takes out.</summary>
public sealed class VolumeService(VolumeManager volumes) : SystemService
{
    private static readonly TimeSpan s_interval = TimeSpan.FromSeconds(1);

    public override string Name => "volumes";

    public override string Description => "Notices USB sticks and CDs";

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        do
        {
            volumes.Refresh();
        }
        while (process.Sleep(s_interval));
    }
}
