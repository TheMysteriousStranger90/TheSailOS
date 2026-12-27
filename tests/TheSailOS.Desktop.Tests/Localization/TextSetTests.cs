using System.Reflection;
using System.Text.RegularExpressions;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings;

namespace TheSailOS.Desktop.Tests.Localization;

public sealed partial class TextSetTests
{
    public static TheoryData<InterfaceLanguage> Languages => [.. Enum.GetValues<InterfaceLanguage>()];

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryText_HasThePlaceholdersOfTheEnglishOne(InterfaceLanguage language)
    {
        foreach ((string name, string english) in GetTexts(TextSet.English))
        {
            string text = GetTexts(TextSet.For(language))[name];

            // A hint may be missing, but then in all languages.
            Assert.Equal(string.IsNullOrWhiteSpace(english), string.IsNullOrWhiteSpace(text));
            Assert.True(name.EndsWith(".Hint", StringComparison.Ordinal) || text.Length > 0, name);
            Assert.Equal(
                Placeholder().Matches(english).Select(match => match.Value).Order(),
                Placeholder().Matches(text).Select(match => match.Value).Order());
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Lists_ForChoices_AreAsLongAsTheChoices(InterfaceLanguage language)
    {
        SettingsTextSet texts = TextSet.For(language).Settings;

        Assert.Equal(Enum.GetValues<AccentColor>().Length, texts.AccentNames.Distinct().Count());
        Assert.Equal(Enum.GetValues<WallpaperScene>().Length - 1, texts.SceneNames.Distinct().Count());
        Assert.Equal(TextSet.English.Settings.ServiceNames.Keys.Order(), texts.ServiceNames.Keys.Order());

        AppTextSet apps = TextSet.For(language).Apps;
        Assert.Equal(Enum.GetValues<FileKind>().Length, apps.KindNames.Distinct().Count());
        Assert.Equal(Enum.GetValues<ProcessKind>().Length, apps.ProcessKinds.Distinct().Count());
        Assert.Equal(Enum.GetValues<EventLevel>().Length, apps.LevelNames.Distinct().Count());
    }

    [Theory]
    [InlineData(InterfaceLanguage.English, "Friday, 25 December")]
    [InlineData(InterfaceLanguage.Russian, "пятница, 25 декабря")]
    [InlineData(InterfaceLanguage.Italian, "venerdì 25 dicembre")]
    public void FormatDate_Christmas_ReadsNaturally(InterfaceLanguage language, string expected) =>
        Assert.Equal(expected, TextSet.For(language).FormatDate(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero)));

    [Theory]
    [MemberData(nameof(Languages))]
    public void Days_AndMonths_AreComplete(InterfaceLanguage language)
    {
        TextSet texts = TextSet.For(language);

        Assert.Equal(7, texts.Days.Distinct().Count());
        Assert.Equal(12, texts.Months.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Describe_EveryProblem_HasItsOwnText(InterfaceLanguage language)
    {
        AccountProblem[] problems = Enum.GetValues<AccountProblem>();

        Assert.Equal(problems.Length, problems.Select(problem => TextSet.For(language).Describe(problem, 8)).Distinct().Count());
        Assert.Contains("8", TextSet.For(language).Describe(AccountProblem.PasswordTooShort, 8), StringComparison.Ordinal);
    }

    private static Dictionary<string, string> GetTexts(TextSet texts)
    {
        var result = new Dictionary<string, string>();
        foreach (object set in new object[] { texts, texts.Settings, texts.Apps })
        {
            foreach (PropertyInfo property in set.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                switch (property.GetValue(set))
                {
                    case string text:
                        result.Add($"{set.GetType().Name}.{property.Name}", text);
                        break;
                    case SettingText line:
                        result.Add($"{property.Name}.Title", line.Title);
                        result.Add($"{property.Name}.Hint", line.Hint);
                        break;
                }
            }
        }

        return result;
    }

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Placeholder();
}
