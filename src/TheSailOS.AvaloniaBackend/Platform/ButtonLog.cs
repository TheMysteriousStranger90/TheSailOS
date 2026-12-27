namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>
/// Remembers when mouse buttons go down and up. An interrupt writes, one thread reads: neither waits for the other,
/// and nothing is allocated. So a click survives while the thread that looks at the devices has to wait.
/// </summary>
public sealed class ButtonLog
{
    private const int Capacity = 64;

    private readonly (int X, int Y, PointerButtons Buttons)[] _changes = new (int, int, PointerButtons)[Capacity];
    private PointerButtons _last;
    private int _written;
    private int _read;

    /// <summary>Notes the state of the mouse if a button has changed. May run in an interrupt.</summary>
    public void Record(int x, int y, PointerButtons buttons)
    {
        // When it is full the reader has been away for dozens of clicks; it finds the last state in the device itself.
        if (buttons == _last || _written - Volatile.Read(ref _read) == Capacity)
        {
            return;
        }

        _last = buttons;
        _changes[_written % Capacity] = (x, y, buttons);
        Volatile.Write(ref _written, _written + 1);
    }

    /// <summary>Forgets what was not taken yet. For the thread that reads.</summary>
    public void Clear() => Volatile.Write(ref _read, Volatile.Read(ref _written));

    /// <summary>The oldest change that was not taken yet.</summary>
    public bool TryTake(out (int X, int Y, PointerButtons Buttons) change)
    {
        if (_read == Volatile.Read(ref _written))
        {
            change = default;
            return false;
        }

        change = _changes[_read % Capacity];
        Volatile.Write(ref _read, _read + 1);
        return true;
    }
}
