using System.Runtime.CompilerServices;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Time;

namespace TheSailOS.Kernel.Hardware;

/// <summary>
/// The clock of the machine. Libraries such as the one for HTTPS read <see cref="DateTime.UtcNow"/> and know nothing
/// about the correction in the settings, and with a wrong date no certificate is valid. So the correction goes into the
/// clock of Cosmos too, and this class takes it out again for <see cref="SystemClock"/>, which adds it itself.
/// </summary>
internal sealed class HardwareClock : TimeProvider
{
    private const string CosmosClock = "Cosmos.Kernel.HAL.X64.CmosRtc, Cosmos.Kernel.HAL.X64";

    private long _correction;

    private HardwareClock()
    {
    }

    public static HardwareClock Instance { get; } = new();

    public override DateTimeOffset GetUtcNow() => new(DateTime.UtcNow.Ticks - Volatile.Read(ref _correction), TimeSpan.Zero);

    /// <summary>Follows the correction in the settings of the opened volume.</summary>
    public void Follow(SystemSettings settings)
    {
        Correct(settings);
        settings.Changed += name =>
        {
            if (name == SystemClock.CorrectionSetting)
            {
                Correct(settings);
            }
        };
    }

    private void Correct(SystemSettings settings)
    {
        long correction = settings[SystemClock.CorrectionSetting] * TimeSpan.TicksPerSecond;
        if (GetInstance(null) is { } clock)
        {
            SetStart(clock, GetStart(clock) + correction - _correction);
            Volatile.Write(ref _correction, correction);
        }
    }

    // Cosmos 3.0.105 has no way to set its clock. It counts from the time of the start, which is a property of an internal class.
    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "get_Instance")]
    [return: UnsafeAccessorType(CosmosClock)]
    private static extern object? GetInstance([UnsafeAccessorType(CosmosClock)] object? type);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_BootTimeTicks")]
    private static extern long GetStart([UnsafeAccessorType(CosmosClock)] object clock);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_BootTimeTicks")]
    private static extern void SetStart([UnsafeAccessorType(CosmosClock)] object clock, long value);
}
