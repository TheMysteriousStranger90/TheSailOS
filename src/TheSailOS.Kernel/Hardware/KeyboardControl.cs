using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Timers;
using TheSailOS.Core.Input;

namespace TheSailOS.Kernel.Hardware;

/// <summary>Gives Cosmos the layouts of the system.</summary>
internal sealed class KeyboardControl : IKeyboardControl
{
    /// <summary>One turn of the timer.</summary>
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(10);

    private readonly Dictionary<string, SailKeyboardLayout> _layouts = [];

    private bool _wasHeld;
    private bool _isRequested;

    /// <summary>
    /// The keys are looked at in the timer interrupt: a thread may have to wait longer than somebody holds two keys,
    /// for example while the desktop draws everything anew.
    /// </summary>
    public KeyboardControl() => TimerManager.ScheduleRecurring(WatchSwitch, s_interval);

    public bool TakeSwitch() => Interlocked.Exchange(ref _isRequested, false);

    public void Use(KeyboardLayoutDefinition layout)
    {
        if (!_layouts.TryGetValue(layout.Code, out SailKeyboardLayout? adapter))
        {
            adapter = new SailKeyboardLayout(layout);
            _layouts.Add(layout.Code, adapter);
        }

        KeyboardManager.SetLayout(adapter);
        SerialLog.WriteLine($"keyboard {layout.Code}");
    }

    /// <summary>Runs in an interrupt: nothing here may wait or make objects.</summary>
    private void WatchSwitch()
    {
        bool isHeld = KeyboardManager.AltPressed && KeyboardManager.ShiftPressed;
        if (isHeld && !_wasHeld)
        {
            Volatile.Write(ref _isRequested, true);
        }

        _wasHeld = isHeld;
    }
}
