using TheSailOS.AvaloniaBackend;
using TheSailOS.Core;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Desktop.Tests;

/// <summary>A desktop context on a temporary system. It is its own host and power switch and remembers what they were told.</summary>
internal sealed class TestDesktop : IDesktopHost, IPowerControl, IDisposable
{
    private readonly List<string> _log = [];

    public TestDesktop(bool withUsers = true)
    {
        Volume = new TemporarySystem(withUsers);
        var runtime = new SystemRuntime(Volume.System, Probe, Network, Sound, Keyboard, Disks);
        Context = new DesktopContext(runtime, this, this);
    }

    public TemporarySystem Volume { get; }

    public DesktopContext Context { get; }

    public FakeProbe Probe { get; } = new();

    public FakeNetwork Network { get; } = new();

    public FakeSound Sound { get; } = new();

    public FakeKeyboard Keyboard { get; } = new();

    public FakeDisks Disks { get; } = new();

    public bool HasTextConsole => true;

    public (int Width, int Height) ScreenSize => (1280, 800);

    /// <summary>What the host was told last.</summary>
    public DesktopPreferences Used { get; private set; } = new();

    public SailAvaloniaHost? Screen { get; set; }

    public int ConsoleSwitches { get; private set; }

    public string? PowerCall { get; private set; }

    public IReadOnlyList<string> Log
    {
        get
        {
            lock (_log)
            {
                return [.. _log];
            }
        }
    }

    /// <summary>Passed on to the real host once there is one.</summary>
    public void Use(DesktopPreferences preferences)
    {
        Used = preferences;
        if (Screen is { } screen)
        {
            App.UseColors(preferences.Theme, preferences.Accent);
            screen.Scaling = preferences.Scale / 100.0;
            screen.PointerScaling = preferences.PointerSize / 100.0;
        }
    }

    public void SaveScreen(Stream target) => Screen?.SaveFrame(target);

    public void ShowTextConsole() => ConsoleSwitches++;

    public void Shutdown() => PowerCall = "shutdown";

    public void Restart() => PowerCall = "restart";

    void IDesktopHost.Log(string message)
    {
        lock (_log)
        {
            _log.Add(message);
        }
    }

    public void Dispose()
    {
        // Something may still be saved on another thread.
        for (int i = 0; i < 100 && Context.Runtime.Processes.Processes.Count > 0; i++)
        {
            Thread.Sleep(10);
        }

        Volume.Dispose();
    }
}
