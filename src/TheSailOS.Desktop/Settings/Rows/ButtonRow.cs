using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>Something that can be done, or one thing of a list with what can be done to it.</summary>
public sealed class ButtonRow(Func<TextSet, SettingText> text, params IReadOnlyList<RowButton> buttons) : SettingRow(text)
{
    public IReadOnlyList<RowButton> Buttons => buttons;

    public override void Refresh()
    {
        base.Refresh();
        foreach (RowButton button in buttons)
        {
            button.Refresh();
        }
    }
}
