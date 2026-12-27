using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class LanguageSection : SettingsSection
{
    private const string DefaultSetting = "desktop.language";

    public LanguageSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new ChoiceRow(
            static texts => texts.Settings.Language,
            [
                .. Enum.GetValues<InterfaceLanguage>().Select(language => new OptionViewModel(
                    $"my-language-{TextSet.For(language).Code}",
                    () => TextSet.For(language).Name,
                    () => Preferences.Language == language,
                    () => Change(Preferences with { Language = language }))),
            ]));
        Add(new ChoiceRow(
            static texts => texts.Settings.DefaultLanguage,
            [
                .. Enum.GetValues<InterfaceLanguage>().Select(language => new OptionViewModel(
                    $"default-language-{TextSet.For(language).Code}",
                    () => TextSet.For(language).Name,
                    () => Runtime.System.Settings[DefaultSetting] == (int)language,
                    () => ChangeSetting(DefaultSetting, (int)language))),
            ])
        {
            IsSystem = true,
        });
    }
}
