using Cosmos.Kernel.System.Sessions;
using TheSailOS.Core;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Kernel.Commands;
using TheSailOS.Kernel.Graphics;
using TheSailOS.Kernel.Hardware;
using TheSailOS.Kernel.Plugs;
using TheSailOS.Kernel.Storage;
using Sys = Cosmos.Kernel.System;

namespace TheSailOS.Kernel;

/// <summary>Entry point: opens the system volume, starts the services and a shell on each console.</summary>
public sealed class SailKernel : Sys.Kernel
{
    /// <summary>The desktop runs on the first console too. A stack has no guard at its end, so there is plenty of room.</summary>
    private const int FirstConsoleStackSize = 4 * 1024 * 1024;

    /// <summary>For the services and what usually runs next to them.</summary>
    private const int SpareThreads = 8;

    protected override void BeforeRun()
    {
        ConsoleFont.Install();
        ShellConsole.ShowBanner();
        DesktopScreen? desktop = null;
        SystemRuntime runtime = SystemDisk.Open(new ConsoleWriter(ConsoleColor.Red), system => CreateRuntime(system, out desktop));
        runtime.System.Log.Written += static (level, message) =>
        {
            if (level != EventLevel.Info)
            {
                SerialLog.WriteLine($"{level}: {message}");
            }
        };
        ProcessTable.Prepare(SpareThreads);
        runtime.Services.StartAll();

        MethodIndex.Build();
        SerialLog.WriteLine($"{MethodIndex.Count} methods in the index");

        // tools/Test-Kernel.ps1 looks for this line.
        SerialLog.WriteLine($"heap check: {HeapCheck.CountUncleanObjects()} unclean objects");
        SerialLog.WriteLine($"heap check: many references {(HeapCheck.KeepsManyReferences() ? "kept" : "lost")}");
        SerialLog.WriteLine($"heap check: {HeapCheck.CountLostHashCodes(runtime.Processes)} lost hash codes");
        SerialLog.WriteLine($"heap check: too much is {(HeapCheck.RefusesTooMuch(runtime.Processes) is { } milliseconds ? $"refused in {milliseconds} ms" : "allowed")}");
        SerialLog.WriteLine($"cipher check: {CipherCheck.CountMistakes()} mistakes");

        SailSystem system = runtime.System;

        // The main thread of Cosmos is the idle thread: it gets no time while any other thread works, so with the
        // shell on it a background job would stop the keyboard.
        new Thread(new ShellConsole(runtime, number: 1, desktop).Run, FirstConsoleStackSize).Start();
        for (int number = 2; number <= system.Settings.ConsoleCount; number++)
        {
            StartVirtualConsole(runtime, number);
        }

        // tools/Test-Kernel.ps1 waits for this line. Alt+F2 works from here on.
        SerialLog.WriteLine($"{ProductInfo.Name} {ProductInfo.Version} ready, {(system.IsLive ? "live" : system.NeedsSetup ? "new" : "installed")}");
    }

    protected override void Run() => Thread.Sleep(Timeout.Infinite);

    private static void StartVirtualConsole(SystemRuntime runtime, int number)
    {
        ConsoleSession console = SessionManager.CreateVirtualConsole();
        SessionManager.Start(console, () =>
        {
            // Nobody logs in on a console that was never shown.
            while (!console.IsActive)
            {
                Thread.Sleep(100);
            }

            ShellConsole.ShowBanner();
            new ShellConsole(runtime, number).Run();
        });
    }

    private static SystemRuntime CreateRuntime(SailSystem system, out DesktopScreen desktop)
    {
        HardwareClock.Instance.Follow(system.Settings);
        var runtime = new SystemRuntime(system, new SystemProbe(), new NetworkControl(), new SoundCard(), new KeyboardControl(), new DiskControl());
        var power = new PowerControl(system);
        desktop = new DesktopScreen(runtime, power);
        runtime.Commands.Register(new MemoryCommand());
        runtime.Commands.Register(new DesktopCommand(desktop));
        runtime.Commands.Register(new RebootCommand(power));
        runtime.Commands.Register(new ShutdownCommand(power));
        return runtime;
    }
}
