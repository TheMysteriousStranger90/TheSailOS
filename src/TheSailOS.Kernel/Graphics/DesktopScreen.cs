using Avalonia.Threading;
using Cosmos.Kernel.HAL.Devices.Display;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend;
using TheSailOS.Core;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Desktop;
using TheSailOS.Desktop.Remote;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Kernel.Graphics;

/// <summary>Runs the desktop on the first console.</summary>
internal sealed class DesktopScreen(SystemRuntime runtime, IPowerControl power) : IDesktopHost
{
    /// <summary>The console of the desktop; Alt+F1 shows it.</summary>
    public const int Console = 1;
    private const int TextConsole = 2;

    /// <summary>So many errors within one report interval mean that the desktop does not work any more.</summary>
    private const int MaximumErrors = 20;
    private static readonly TimeSpan s_reportInterval = TimeSpan.FromSeconds(5);

    // Avalonia can be started only once, so it is kept when the user returns to the shell.
    private SailAvaloniaHost? _host;
    private CanvasSink? _screen;
    private Action? _leave;
    private DeviceInput? _input;
    private RemoteDesktop? _remote;
    private DesktopPreferences _preferences = new();
    private int _errors;

    public bool IsRunning { get; private set; }

    public bool HasTextConsole => runtime.System.Settings.ConsoleCount >= TextConsole;

    public (int Width, int Height) ScreenSize => _screen is { } screen ? (screen.Width, screen.Height) : default;

    public IReadOnlyList<(int Width, int Height)> ScreenSizes { get; private set; } = [];

    public bool SetScreenSize(int width, int height)
    {
        if (_host is not { } host || _screen is not { } screen || !ScreenSizes.Contains((width, height)))
        {
            return false;
        }

        SwitchMode(width, height);
        screen.FollowDisplay();
        PlacePointer(screen.Width, screen.Height);
        host.FollowDisplay();
        _remote?.Open(_preferences);
        SerialLog.WriteLine($"desktop screen {screen.Width}x{screen.Height}");
        return (screen.Width, screen.Height) == (width, height);
    }

    public void Use(DesktopPreferences preferences)
    {
        // While the first view is being made there is no host yet; it gets them then.
        _preferences = preferences;
        App.UseColors(preferences.Theme, preferences.Accent);
        _input?.Use(preferences);
        _remote?.Use(preferences);
        if (_host is { } host)
        {
            host.Scaling = preferences.Scale / 100.0;
            host.PointerScaling = preferences.PointerSize / 100.0;
        }
    }

    public void SaveScreen(Stream target) => _host?.SaveFrame(target);

    public void ShowTextConsole() => SessionManager.Switch(TextConsole);

    public void Log(string message) => SerialLog.WriteLine(message);

    /// <summary>Shows the desktop until its user leaves it, which is possible only with the session of a shell.</summary>
    /// <param name="session">The session of a shell, or <see langword="null"/> to begin with the login.</param>
    public void Run(ShellSession? session)
    {
        using var running = new CancellationTokenSource();
        _leave = running.Cancel;
        long started = Environment.TickCount64;
        if (_host is null || _screen is null)
        {
            Start(session);
        }
        else
        {
            _host.Show(CreateView(session));
        }

        SerialLog.WriteLine($"desktop started in {Environment.TickCount64 - started} ms");
        var input = new DeviceInput();
        input.Use(_preferences);
        _input = input;
        SailProcess watcher = runtime.Processes.Start("input", Identity.SystemName, ProcessKind.Service, input.Watch);
        IsRunning = true;
        _remote!.Open(_preferences);
        try
        {
            Run(_host!, _screen!, input, running.Token);
        }
        finally
        {
            IsRunning = false;
            _remote.Close();
            _leave = null;
            _input = null;
            watcher.Cancel();
        }

        Report(_host!);
    }

    private void Run(SailAvaloniaHost host, CanvasSink screen, DeviceInput input, CancellationToken token)
    {
        long nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
        while (!token.IsCancellationRequested)
        {
            try
            {
                Run();
            }
            catch (OutOfMemoryException exception) when (++_errors < MaximumErrors)
            {
                // Drawing needs large pieces of memory for a moment. Without one a picture is late, but the windows stay.
                SerialLog.WriteLine($"desktop had no memory for a frame\n{exception.StackTrace}");
                SailAvaloniaHost.FreeMemory();
            }
        }

        void Run() => host.Run(
            () =>
            {
                input.Dispatch(host, screen);
                _remote!.Update();
                if (Environment.TickCount64 >= nextReport)
                {
                    nextReport = Environment.TickCount64 + (long)s_reportInterval.TotalMilliseconds;
                    _errors = 0;
                    Report(host);
                }
            },
            static () => Thread.Sleep(1),
            token);
    }

    private void Start(ShellSession? session)
    {
        ScreenSizes = FindScreenSizes();
        (int width, int height) = (runtime.System.Settings["screen.width"], runtime.System.Settings["screen.height"]);
        Canvas canvas = ScreenSizes.Contains((width, height)) ? SwitchMode(width, height) : Canvas.GetFullScreen();
        PlacePointer(canvas.Width, canvas.Height);
        SerialLog.WriteLine($"desktop screen {canvas.Width}x{canvas.Height}, {ScreenSizes.Count} sizes to choose from");

        _screen = new CanvasSink(canvas);
        _host = SailAvaloniaHost.Start<App>(_screen, () => CreateView(session), new EmbeddedFont(DesktopFont.Folder, DesktopFont.Family));
        _remote = new RemoteDesktop(_host, runtime.Screen);
        Use(_preferences);
        Dispatcher.UIThread.UnhandledException += OnUnhandledException;
    }

    /// <summary>Only some displays can be switched, today those of VMware. All others keep what the boot loader has chosen.</summary>
    private static IReadOnlyList<(int Width, int Height)> FindScreenSizes()
    {
        var sizes = new List<(int Width, int Height)>();
        if (DisplayManager.Primary is { } device && device.TryGetFacet(out IDisplayModes? modes))
        {
            foreach (DisplayMode mode in modes.Modes)
            {
                if (mode.BitsPerPixel == 32 && ScreenSizing.IsUsual(mode.Width, mode.Height) && !sizes.Contains((mode.Width, mode.Height)))
                {
                    sizes.Add((mode.Width, mode.Height));
                }
            }
        }

        return [.. sizes.Order()];
    }

    private static Canvas SwitchMode(int width, int height) => Canvas.GetFullScreen(new Mode(width, height, ColorDepth.ColorDepth32));

    private static void PlacePointer(int width, int height)
    {
        MouseManager.SetScreenSize(width, height);
        MouseManager.SetPosition(width / 2, height / 2);
    }

    private RootView CreateView(ShellSession? session)
    {
        var root = new RootViewModel(new DesktopContext(runtime, power, this), session);
        root.ExitRequested += (_, _) => _leave?.Invoke();
        return new RootView { DataContext = root };
    }

    /// <summary>An error in one click must not close the windows of the user.</summary>
    private void OnUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs args)
    {
        // The names of methods, but not the message: it may contain something the user typed.
        SerialLog.WriteLine($"desktop error {args.Exception.GetType().Name}\n{args.Exception.StackTrace}");
        args.Handled = ++_errors < MaximumErrors;
    }

    private void Report(SailAvaloniaHost host)
    {
        ulong usedMebibytes = (MemoryDiagnostics.TotalPages - MemoryDiagnostics.FreePages) * MemoryDiagnostics.PageSizeBytes / (1024 * 1024);
        SerialLog.WriteLine(
            $"desktop frames={host.Frames.Count} average={host.Frames.AverageMilliseconds:F1} ms max={host.Frames.MaxMilliseconds:F1} ms "
            + $"memory={usedMebibytes} MiB collections={MemoryDiagnostics.TotalCollections} pause={runtime.Memory.LongestPause.TotalMilliseconds:F0} ms");
        host.Frames.Reset();
    }
}
