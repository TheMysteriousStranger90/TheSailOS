using TheSailOS.Core.Input;

namespace TheSailOS.Core.Tests.Input;

public sealed class KeyboardLayoutTests
{
    private const byte KeyRightOfP = 0x1A;
    private const byte KeyC = 0x2E;

    [Fact]
    public void All_Layouts_DescribeTheSameKeysOnce()
    {
        byte[] expected = [.. KeyboardLayouts.English.Keys.Select(key => key.ScanCode)];

        Assert.Equal(48, expected.Distinct().Count());
        Assert.All(KeyboardLayouts.All, layout => Assert.Equal(expected, layout.Keys.Select(key => key.ScanCode)));
    }

    [Theory]
    [InlineData("en", KeyRightOfP, '[', '{', '\0', '\0')]
    [InlineData("ru", KeyRightOfP, 'х', 'Х', '[', '{')]
    [InlineData("it", KeyRightOfP, 'è', 'é', '[', '{')]
    [InlineData("it", 0x12, 'e', 'E', '€', '\0')]
    [InlineData("it", 0x27, 'ò', 'ç', '@', '\0')]
    [InlineData("it", 0x28, 'à', '°', '#', '\0')]
    [InlineData("it", 0x2B, 'ù', '§', '\0', '\0')]
    [InlineData("it", 0x1B, '+', '*', ']', '}')]
    [InlineData("it", 0x0D, 'ì', '^', '~', '\0')]
    [InlineData("it", 0x56, '<', '>', '\0', '\0')]
    [InlineData("ru", 0x29, 'ё', 'Ё', '`', '~')]
    [InlineData("ru", 0x04, '3', '№', '3', '#')]
    [InlineData("ru", 0x2B, '\\', '/', '\\', '|')]
    [InlineData("ru", 0x35, '.', ',', '/', '?')]
    [InlineData("ru", KeyC, 'с', 'С', 'c', 'C')]
    public void Keys_InTheirPlace_TypeWhatIsPrintedOnThem(string code, byte scanCode, char normal, char shifted, char third, char thirdShifted)
    {
        KeyDefinition key = KeyboardLayouts.Find(code)!.Keys.Single(key => key.ScanCode == scanCode);

        Assert.Equal((normal, shifted, third, thirdShifted), (key.Normal, key.Shifted, key.Third, key.ThirdShifted));
    }

    [Theory]
    [InlineData("ru", "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ")]
    [InlineData("it", "abcdefghijklmnopqrstuvwxyzàèéìòù€")]
    public void Keys_OfALanguage_TypeAllItsLetters(string code, string letters) => Assert.Empty(letters.Except(GetCharacters(code)));

    /// <summary>A shell without these characters could not be used.</summary>
    [Fact]
    public void Keys_OfEveryLayout_TypeAllOfAscii()
    {
        IEnumerable<char> ascii = Enumerable.Range('!', '~' - '!' + 1).Select(code => (char)code);

        Assert.All(KeyboardLayouts.All, layout => Assert.Empty(ascii.Except(GetCharacters(layout.Code))));
    }

    [Fact]
    public void IsLetter_OnlyLettersFollowCapsLock()
    {
        IReadOnlyList<KeyDefinition> italian = KeyboardLayouts.Italian.Keys;

        Assert.True(italian.Single(key => key.Normal == 'q').IsLetter);
        Assert.False(italian.Single(key => key.Normal == 'è').IsLetter);
        Assert.False(italian.Single(key => key.Normal == '1').IsLetter);
    }

    private static SortedSet<char> GetCharacters(string code) =>
        [.. KeyboardLayouts.Find(code)!.Keys.SelectMany(key => new[] { key.Normal, key.Shifted, key.Third, key.ThirdShifted })];
}
