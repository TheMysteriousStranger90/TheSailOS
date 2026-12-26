using TheSailOS.Core.Input;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class KeyboardSection : SettingsSection
{
    public KeyboardSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new ChoiceRow(static texts => texts.Settings.Layout, CreateOptions("my-layout", () => Runtime.Keyboard.Current, layout =>
        {
            Runtime.Keyboard.Use(layout);
            Refresh();
            return Task.CompletedTask;
        })));
        Add(new ChoiceRow(static texts => texts.Settings.DefaultLayout, CreateOptions(
            "default-layout",
            () => Runtime.Keyboard.Default,
            layout => ChangeSetting("keyboard.layout", KeyboardLayouts.All.Index().First(pair => pair.Item == layout).Index)))
        {
            IsSystem = true,
        });
        Add(new FormRow(static texts => texts.Settings.TryKeyboard, button: null, submit: null, new FieldViewModel("try", static () => "") { Width = 360 }));
    }

    private static OptionViewModel[] CreateOptions(string id, Func<KeyboardLayoutDefinition> current, Func<KeyboardLayoutDefinition, Task> choose) =>
    [
        .. KeyboardLayouts.All.Select(layout => new OptionViewModel(
            $"{id}-{layout.Code}", () => $"{layout.Code.ToUpperInvariant()}  {layout.Name}", () => current() == layout, () => choose(layout))),
    ];
}
