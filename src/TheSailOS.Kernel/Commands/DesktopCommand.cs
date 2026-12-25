using Cosmos.Kernel.System;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend;
using TheSailOS.Core.Shell;
using TheSailOS.Desktop;
using TheSailOS.Kernel.Graphics;

namespace TheSailOS.Kernel.Commands;

/// <summary>Shows the Avalonia screen until the user leaves it.</summary>
internal sealed class DesktopCommand : IShellCommand
{
    private static readonly TimeSpan s_reportInterval = TimeSpan.FromSeconds(5);

    // Avalonia can be started only once, so the screen is kept when the user returns to the shell.
    private static SailAvaloniaHost? s_host;
    private static DeviceInput? s_input;
    private static CancellationTokenSource s_session = new();

    public string Name => "desktop";

    public bool RequiresScreen => true;

    public string Summary => "Starts the graphical desktop (prototype)";

    public string Usage => "desktop";

    public int Execute(CommandContext context)
    {
        // The threads of the other consoles have a stack too small for Avalonia, and it can run only once.
        if (!ReferenceEquals(SessionManager.Current, SessionManager.Primary))
        {
            context.Error.WriteLine($"{Name}: the desktop runs on the first console only (Alt+F1)");
            return ExitCode.Failure;
        }

        s_session = new CancellationTokenSource();
        long started = Environment.TickCount64;
        if (s_host is null || s_input is null)
        {
            (s_host, s_input) = Start();
        }

        SailAvaloniaHost host = s_host;
        DeviceInput input = s_input;
        SerialLog.WriteLine($"desktop started in {Environment.TickCount64 - started} ms");

        long nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
        host.Run(
            () =>
            {
                input.Poll();
                if (Environment.TickCount64 >= nextReport)
                {
                    nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
                    Report(host);
                }
            },
            Power.Halt,
            s_session.Token);

        Report(host);
        Console.Clear();
        return ExitCode.Success;
    }

    private static (SailAvaloniaHost Host, DeviceInput Input) Start()
    {
        Canvas canvas = Canvas.GetFullScreen();
        MouseManager.SetScreenSize(canvas.Width, canvas.Height);
        MouseManager.SetPosition(canvas.Width / 2, canvas.Height / 2);

        var viewModel = new PrototypeViewModel();
        viewModel.ExitRequested += static (_, _) => s_session.Cancel();
        viewModel.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(PrototypeViewModel.Clicks) or nameof(PrototypeViewModel.IsDark))
            {
                SerialLog.WriteLine($"desktop clicks={viewModel.Clicks} dark={viewModel.IsDark}");
            }
        };

        var screen = new CanvasSink(canvas);
        SailAvaloniaHost host = SailAvaloniaHost.Start<App>(screen, () => PrototypeScreen.Create(viewModel));
        return (host, new DeviceInput(host, screen));
    }

    private static void Report(SailAvaloniaHost host)
    {
        ulong usedMebibytes = (MemoryDiagnostics.TotalPages - MemoryDiagnostics.FreePages) * MemoryDiagnostics.PageSizeBytes / (1024 * 1024);
        SerialLog.WriteLine(
            $"desktop frames={host.Frames.Count} average={host.Frames.AverageMilliseconds:F1} ms max={host.Frames.MaxMilliseconds:F1} ms "
            + $"memory={usedMebibytes} MiB collections={MemoryDiagnostics.TotalCollections}");
        host.Frames.Reset();
    }
}
