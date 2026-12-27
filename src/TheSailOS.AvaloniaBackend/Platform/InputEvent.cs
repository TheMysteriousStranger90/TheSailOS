using Avalonia.Input;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>Something that happened to a device. Which values are set depends on the kind.</summary>
internal readonly record struct InputEvent(
    InputEventKind Kind,
    long Time,
    KeyModifiers Modifiers,
    int X = 0,
    int Y = 0,
    PointerButtons Buttons = PointerButtons.None,
    int Lines = 0,
    Key Key = Key.None,
    string? Text = null);
