using Cosmos.Build.API.Attributes;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Cosmos 3.0.105 has no event for Alt and Shift: it only sets these properties. <see cref="KeyboardReports"/> learns
/// about them here. Look whether that is still so after an update.
/// </summary>
[Plug("Cosmos.Kernel.System.Input.KeyboardManager")]
internal static class KeyboardManagerPlug
{
    [PlugMember("get_AltPressed")]
    public static bool GetAltPressed() => KeyboardReports.IsAltDown;

    [PlugMember("set_AltPressed")]
    public static void SetAltPressed(bool value) => KeyboardReports.SetAlt(value);

    [PlugMember("get_ShiftPressed")]
    public static bool GetShiftPressed() => KeyboardReports.IsShiftDown;

    [PlugMember("set_ShiftPressed")]
    public static void SetShiftPressed(bool value) => KeyboardReports.SetShift(value);
}
