using Cosmos.Kernel.System.Sessions;
using TheSailOS.Core;
using TheSailOS.Kernel.Commands;
using TheSailOS.Kernel.Hardware;
using TheSailOS.Kernel.Storage;
using Sys = Cosmos.Kernel.System;

namespace TheSailOS.Kernel;

/// <summary>Entry point: opens the system volume, starts the services and a shell on each console.</summary>
public sealed class SailKernel : Sys.Kernel
{
    /// <summary>The desktop runs on the first console too. A stack has no guard at its end, so there is plenty of room.</summary>
    private const int FirstConsoleStackSize = 4 * 1024 * 1024;

    protected override void BeforeRun()
    {
        ConsoleFont.Install();
        ShellConsole.ShowBanner();
        SystemRuntime runtime = SystemDisk.Open(new ConsoleWriter(ConsoleColor.Red), CreateRuntime);
        runtime.Services.StartAll();

        // tools/Test-Kernel.ps1 waits for this line.
        SailSystem system = runtime.System;
        SerialLog.WriteLine($"{ProductInfo.Name} {ProductInfo.Version} ready, {(system.IsLive ? "live" : system.NeedsSetup ? "new" : "installed")}");

        // The main thread of Cosmos is the idle thread: it gets no time while any other thread works, so with the
        // shell on it a background job would stop the keyboard.
        new Thread(new ShellConsole(runtime, number: 1).Run, FirstConsoleStackSize).Start();
        for (int number = 2; number <= system.Settings.ConsoleCount; number++)
        {
            StartVirtualConsole(runtime, number);
        }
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

    private static SystemRuntime CreateRuntime(SailSystem system)
    {
        var runtime = new SystemRuntime(system, TimeProvider.System, new SystemProbe(), new NetworkControl(), new SoundCard(), new KeyboardControl());
        runtime.Commands.Register(new ClearCommand());
        runtime.Commands.Register(new MemoryCommand());
        runtime.Commands.Register(new DesktopCommand(runtime.Processes));
        runtime.Commands.Register(new DisksCommand(system));
        runtime.Commands.Register(new FreeSpaceCommand(system));
        runtime.Commands.Register(new SetupDiskCommand(system));
        runtime.Commands.Register(new RebootCommand(system));
        runtime.Commands.Register(new ShutdownCommand(system));
        return runtime;
    }
}
