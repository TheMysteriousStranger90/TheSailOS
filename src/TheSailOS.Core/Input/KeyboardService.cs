using TheSailOS.Core.Processes;
using TheSailOS.Core.Services;
using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Input;

/// <summary>Knows the layout of the keyboard and switches it with Alt+Shift. All consoles share it, as they share the keyboard.</summary>
public sealed class KeyboardService : SystemService
{
    /// <summary>Shorter than anyone can press two keys.</summary>
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromMilliseconds(20);

    private readonly IKeyboardControl _keyboard;
    private readonly SystemSettings _settings;
    private readonly Lock _lock = new();
    private bool _wasHeld;

    public KeyboardService(IKeyboardControl keyboard, SystemSettings settings)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(settings);

        _keyboard = keyboard;
        _settings = settings;
        Current = Default;
        keyboard.Use(Current);
    }

    public override string Name => "keyboard";

    public override string Description => "Switches the keyboard layout with Alt+Shift";

    public KeyboardLayoutDefinition Current { get; private set; }

    /// <summary>The layout after a start.</summary>
    public KeyboardLayoutDefinition Default
    {
        get => KeyboardLayouts.All[_settings["keyboard.layout"]];
        set => _settings.Set("keyboard.layout", KeyboardLayouts.All.Index().First(pair => pair.Item == value).Index);
    }

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        do
        {
            CheckKeys();
        }
        while (process.Sleep(s_checkInterval));
    }

    public void Use(KeyboardLayoutDefinition layout)
    {
        lock (_lock)
        {
            _keyboard.Use(layout);
            Current = layout;
        }
    }

    /// <summary>Goes to the next layout once each time the keys are pressed.</summary>
    internal void CheckKeys()
    {
        bool isHeld = _keyboard.IsSwitchHeld;
        if (isHeld && !_wasHeld)
        {
            int index = KeyboardLayouts.All.Index().First(pair => pair.Item == Current).Index;
            Use(KeyboardLayouts.All[(index + 1) % KeyboardLayouts.All.Count]);
        }

        _wasHeld = isHeld;
    }
}
