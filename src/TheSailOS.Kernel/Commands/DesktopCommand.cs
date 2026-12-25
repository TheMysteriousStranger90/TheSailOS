using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Desktop;
using TheSailOS.Kernel.Graphics;

using Control = Avalonia.Controls.Control;

namespace TheSailOS.Kernel.Commands;

/// <summary>Shows the Avalonia screen until the user leaves it.</summary>
internal sealed class DesktopCommand(ProcessTable processes) : IShellCommand
{
    private static readonly TimeSpan s_reportInterval = TimeSpan.FromSeconds(5);

    // Avalonia can be started only once, so it is kept when the user returns to the shell.
    private static SailAvaloniaHost? s_host;
    private static CanvasSink? s_screen;
    private static CancellationTokenSource s_session = new();

    public string Name => "desktop";

    public bool RequiresScreen => true;

    public string Summary => "Starts the graphical desktop (prototype)";

    public string Usage => "desktop [gallery]   (gallery: a page that shows what can be drawn)";

    public int Execute(CommandContext context)
    {
        if (context.Arguments is not ([] or ["gallery"]))
        {
            return ExitCode.InvalidUsage;
        }

        // The threads of the other consoles have a stack too small for Avalonia, and it can run only once.
        if (!ReferenceEquals(SessionManager.Current, SessionManager.Primary))
        {
            context.Error.WriteLine($"{Name}: the desktop runs on the first console only (Alt+F1)");
            return ExitCode.Failure;
        }

        s_session = new CancellationTokenSource();
        long started = Environment.TickCount64;
        bool isGallery = context.Arguments.Count > 0;
        if (s_host is not { } host || s_screen is not { } screen)
        {
            (host, screen) = Start(isGallery);
        }
        else
        {
            host.Show(CreateView(isGallery));
        }

        SerialLog.WriteLine($"desktop started in {Environment.TickCount64 - started} ms");

        var input = new DeviceInput();
        SailProcess watcher = processes.Start("input", context.Session.UserName, ProcessKind.Service, input.Watch);
        try
        {
            Run(host, screen, input);
        }
        finally
        {
            watcher.Cancel();
        }

        Report(host);
        Console.Clear();
        return ExitCode.Success;
    }

    private static void Run(SailAvaloniaHost host, CanvasSink screen, DeviceInput input)
    {
        long nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
        host.Run(
            () =>
            {
                input.Dispatch(host, screen);
                if (Environment.TickCount64 >= nextReport)
                {
                    nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
                    Report(host);
                }
            },
            static () => Thread.Sleep(1),
            s_session.Token);
    }

    private static (SailAvaloniaHost Host, CanvasSink Screen) Start(bool isGallery)
    {
        Canvas canvas = Canvas.GetFullScreen();
        MouseManager.SetScreenSize(canvas.Width, canvas.Height);
        MouseManager.SetPosition(canvas.Width / 2, canvas.Height / 2);

        s_screen = new CanvasSink(canvas);
        s_host = SailAvaloniaHost.Start<App>(s_screen, () => CreateView(isGallery));
        return (s_host, s_screen);
    }

    private static Control CreateView(bool isGallery)
    {
        if (isGallery)
        {
            var gallery = new GalleryViewModel();
            gallery.ExitRequested += static (_, _) => s_session.Cancel();
            gallery.PropertyChanged += (_, change) => OnGalleryChanged(gallery, change.PropertyName);
            return new GalleryView { DataContext = gallery };
        }

        var prototype = new PrototypeViewModel();
        prototype.ExitRequested += static (_, _) => s_session.Cancel();
        prototype.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(PrototypeViewModel.Clicks) or nameof(PrototypeViewModel.IsDark))
            {
                SerialLog.WriteLine($"desktop clicks={prototype.Clicks} dark={prototype.IsDark}");
            }
        };
        return PrototypeScreen.Create(prototype);
    }

    /// <summary>tools/Test-Kernel.ps1 reads these lines. What was typed is compared, not logged.</summary>
    private static void OnGalleryChanged(GalleryViewModel gallery, string? property)
    {
        switch (property)
        {
            case nameof(GalleryViewModel.ScalePercent) when s_host is { } host:
                host.Scaling = gallery.ScalePercent / 100.0;
                SerialLog.WriteLine($"gallery scale={gallery.ScalePercent}");
                break;
            case nameof(GalleryViewModel.SelectedPort):
                SerialLog.WriteLine($"gallery port={gallery.SelectedPort}");
                break;
            case nameof(GalleryViewModel.LastChoice):
                SerialLog.WriteLine($"gallery choice={gallery.LastChoice}");
                break;
            case nameof(GalleryViewModel.Target) when !string.IsNullOrEmpty(gallery.Target):
                SerialLog.WriteLine($"gallery pasted {gallery.Target.Length} letters, same={gallery.Target == gallery.Source}");
                break;
        }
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
