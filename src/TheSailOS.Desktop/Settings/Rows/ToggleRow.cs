using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Something that is on or off.</summary>
public sealed class ToggleRow(Func<TextSet, SettingText> text, Func<bool> read, Func<bool, Task> write) : SettingRow(text)
{
    private bool? _wanted;

    public bool IsOn
    {
        get => _wanted ?? read();
        set
        {
            if (value != IsOn)
            {
                _ = ChangeAsync(value);
            }
        }
    }

    private async Task ChangeAsync(bool value)
    {
        // Shown at once; if it is not allowed or fails, the switch goes back.
        _wanted = value;
        await write(value);
        _wanted = null;
        Refresh();
    }
}
