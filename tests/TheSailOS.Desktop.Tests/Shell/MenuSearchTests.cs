using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests.Shell;

public sealed class MenuSearchTests
{
    private static readonly MenuEntry[] s_entries =
    [
        Create("about", "About TheSailOS", "Version, user and computer", "О системе", "Informazioni su TheSailOS"),
        Create("shortcuts", "Keyboard shortcuts", "What the keys do", "Клавиши", "Scorciatoie da tastiera"),
        Create("sound", "Sound", "Action", "Звук", "Audio"),
        Create("shutdown", "Shut down", "Action", "Выключить", "Spegni"),
        Create("notes", "Città è più", "Action", "Ещё заметки"),
    ];

    [Theory]
    [InlineData("about", "about")]
    [InlineData("ABO", "about")]
    [InlineData("short", "shortcuts")]
    [InlineData("down", "shutdown")]
    [InlineData("выкл", "shutdown")]
    [InlineData("spe", "shutdown")]
    [InlineData("citta", "notes")]
    [InlineData("еще", "notes")]
    [InlineData("version", "about")]
    [InlineData("фищге", "about")]
    [InlineData("pder", "sound")]
    public void Find_InAnyLanguageOrLayout_PutsTheRightEntryFirst(string query, string expected) =>
        Assert.Equal(expected, MenuSearch.Find(s_entries, query)[0].Id);

    [Fact]
    public void Find_BeginningOfTheTitle_ComesBeforeOtherWords() =>
        Assert.Equal(["shutdown", "shortcuts"], MenuSearch.Find([s_entries[1], s_entries[3]], "sh").Select(entry => entry.Id));

    [Fact]
    public void Find_NothingFits_IsEmpty() => Assert.Empty(MenuSearch.Find(s_entries, "xyzzy"));

    [Fact]
    public void Find_OnlySpaces_GivesEverything() => Assert.Equal(s_entries.Length, MenuSearch.Find(s_entries, "  ").Count);

    private static MenuEntry Create(string id, string title, string description, params string[] keywords) =>
        new(id, "Info", title, description, [id, .. keywords], static () => { });
}
