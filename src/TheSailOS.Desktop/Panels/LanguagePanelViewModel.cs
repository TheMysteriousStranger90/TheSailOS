using TheSailOS.Core.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

public sealed class LanguagePanelViewModel : PanelViewModel
{
    public LanguagePanelViewModel(DesktopContext context, DesktopViewModel desktop)
        : base(context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(desktop);

        Languages =
        [
            .. Enum.GetValues<InterfaceLanguage>().Select(language => new ChoiceViewModel(
                $"language-{TextSet.For(language).Code}",
                TextSet.For(language).Name,
                () => context.Localizer.Language == language,
                () => Choose(() => desktop.Change(desktop.Preferences with { Language = language })))),
        ];
        Layouts =
        [
            .. KeyboardLayouts.All.Select(layout => new ChoiceViewModel(
                $"layout-{layout.Code}",
                $"{layout.Code.ToUpperInvariant()}  {layout.Name}",
                () => context.Runtime.Keyboard.Current == layout,
                () => Choose(() => context.Runtime.Keyboard.Use(layout)))),
        ];
    }

    public override string Id => "language";

    public IReadOnlyList<ChoiceViewModel> Languages { get; }

    public IReadOnlyList<ChoiceViewModel> Layouts { get; }

    public override void Refresh()
    {
        foreach (ChoiceViewModel choice in Languages.Concat(Layouts))
        {
            choice.Refresh();
        }
    }

    private void Choose(Action change)
    {
        change();
        Refresh();
    }
}
