using Cosmos.Build.API.Attributes;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Cosmos 3.0.105 has no event for the mouse. This property is the last thing it sets for each report, so
/// <see cref="MouseReports"/> learns about it here. Look whether that is still so after an update.
/// </summary>
[Plug("Cosmos.Kernel.System.Input.MouseManager")]
internal static class MouseManagerPlug
{
    [PlugMember("get_MiddleButton")]
    public static bool GetMiddleButton() => MouseReports.IsMiddleButtonDown;

    [PlugMember("set_MiddleButton")]
    public static void SetMiddleButton(bool value)
    {
        MouseReports.IsMiddleButtonDown = value;
        MouseReports.Arrived?.Invoke();
    }
}
