namespace TheSailOS.AvaloniaBackend.Platform;

internal enum InputEventKind
{
    Pointer,
    Scroll,
    Key,

    /// <summary>Shift, Control or Alt went down or up.</summary>
    Modifiers,
}
