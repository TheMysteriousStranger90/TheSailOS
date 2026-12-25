using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class ProcessorCommand(ISystemProbe probe) : IShellCommand
{
    private const int MeasurementMilliseconds = 500;

    /// <summary>The first of three CPUID functions that together return the 48 letters of the name.</summary>
    private const uint FirstNameFunction = 0x80000002;

    public string Name => "cpu";

    public string Summary => "Shows the processor and how busy it is";

    public string Usage => "cpu";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        TimeSpan before = probe.BusyTime;
        long start = global::System.Diagnostics.Stopwatch.GetTimestamp();
        Thread.Sleep(MeasurementMilliseconds);
        double busy = (probe.BusyTime - before) / (global::System.Diagnostics.Stopwatch.GetElapsedTime(start) * probe.ProcessorCount);

        context.Output.WriteLine($"Processor:    {GetName()}");
        context.Output.WriteLine($"Architecture: {RuntimeInformation.ProcessArchitecture}");
        context.Output.WriteLine($"In use:       {probe.ProcessorCount}");
        context.Output.WriteLine($"Busy:         {(Math.Clamp(busy, 0, 1) * 100).ToString("F0", CultureInfo.InvariantCulture)} %");
        return ExitCode.Success;
    }

    private static string GetName()
    {
        if (!X86Base.IsSupported || unchecked((uint)X86Base.CpuId(unchecked((int)0x80000000), 0).Eax) < FirstNameFunction + 2)
        {
            return "unknown";
        }

        Span<int> registers = stackalloc int[12];
        for (int i = 0; i < 3; i++)
        {
            (registers[4 * i], registers[(4 * i) + 1], registers[(4 * i) + 2], registers[(4 * i) + 3]) =
                X86Base.CpuId(unchecked((int)(FirstNameFunction + i)), 0);
        }

        return Encoding.ASCII.GetString(MemoryMarshal.AsBytes(registers)).Trim('\0', ' ');
    }
}
