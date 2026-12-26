using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Settings.Rows;

/// <summary>A number with buttons for less and more.</summary>
/// <param name="text">Its name.</param>
/// <param name="values">The steps, rising. The number may lie between them, if it was set somewhere else.</param>
/// <param name="read">The number now.</param>
/// <param name="write">Changes it.</param>
/// <param name="format">The number for people.</param>
public sealed partial class StepperRow(
    Func<TextSet, SettingText> text, IReadOnlyList<int> values, Func<int> read, Func<int, Task> write, Func<int, string> format)
    : SettingRow(text)
{
    private int? _wanted;

    public string ValueText => format(Value);

    public bool CanShrink => Value > values[0];

    public bool CanGrow => Value < values[^1];

    private int Value => _wanted ?? read();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShrinkAsync() => ChangeAsync(values.LastOrDefault(value => value < Value, values[0]));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task GrowAsync() => ChangeAsync(values.FirstOrDefault(value => value > Value, values[^1]));

    private async Task ChangeAsync(int value)
    {
        // The next click counts from here, also while this step is still being saved.
        _wanted = value;
        Refresh();
        await write(value);
        if (_wanted == value)
        {
            _wanted = null;
        }

        Refresh();
    }
}
