using TheSailOS.Core.Consoles;
using TheSailOS.Core.Input;

namespace TheSailOS.Core.Tests.Consoles;

public sealed class ConsoleCodePageTests
{
    [Fact]
    public void Encode_Ascii_IsTheSameString()
    {
        const string Text = "ls -l | wc\n\t~";

        Assert.Same(Text, ConsoleCodePage.Encode(Text));
    }

    [Fact]
    public void Encode_EverythingAKeyboardCanType_HasAGlyph()
    {
        char[] characters = [.. KeyboardLayouts.All.SelectMany(layout => layout.Keys)
            .SelectMany(key => new[] { key.Normal, key.Shifted, key.Third, key.ThirdShifted })
            .Where(character => character is not '\0' and not '?')];

        Assert.DoesNotContain(characters, character => ConsoleCodePage.Encode(character) == '?');
    }

    [Fact]
    public void Encode_UnknownCharacter_IsAQuestionMark() => Assert.Equal("a??b", ConsoleCodePage.Encode("a漢字b"));

    [Fact]
    public void Encode_DifferentCharacters_DoNotShareAGlyphUnlessTheyLookAlike()
    {
        const string Different = "БбГгДдЖжИиЙйЛлПпФфЦцЧчШшЩщЪъЫыЬьЭэЮюЯяàèéìòù€№«»—";

        Assert.Equal(Different.Length, Different.Select(character => (byte)ConsoleCodePage.Encode(character)).Distinct().Count());
        Assert.Equal("ACE", ConsoleCodePage.Encode("АСЕ"));
    }

    [Fact]
    public void Encode_ControlCharacters_AreNeverMade()
    {
        // The console would move the cursor instead of drawing.
        string all = new([.. Enumerable.Range(0x80, 0x2100).Select(code => (char)code)]);

        Assert.DoesNotContain(ConsoleCodePage.Encode(all), char.IsControl);
    }

    [Fact]
    public void CreateFont_BuiltInFont_KeepsAsciiAndAddsTheLetters()
    {
        byte[] original = new byte[512 * 16];
        for (int i = 0; i < original.Length; i++)
        {
            original[i] = (byte)(i / 16);
        }

        byte[]? font = ConsoleCodePage.CreateFont(original);

        Assert.NotNull(font);
        Assert.Equal(256 * 16, font.Length);
        Assert.Equal(original[..(128 * 16)], font[..(128 * 16)]);
        int slot = (byte)ConsoleCodePage.Encode('Г');
        Assert.Equal([0, 0, 0b11111110, 0b11000000], font.AsSpan(slot * 16, 4).ToArray());
    }

    [Fact]
    public void CreateFont_AnotherFont_IsLeftAlone() => Assert.Null(ConsoleCodePage.CreateFont(new byte[256 * 16]));
}
