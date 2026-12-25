using TheSailOS.Core.Storage;
using static TheSailOS.Core.Tests.Storage.TemporaryVolume;

namespace TheSailOS.Core.Tests.Storage;

public sealed class DiskStoreTests : IDisposable
{
    private readonly TemporaryVolume _volume = new();
    private readonly string _file;
    private readonly string _journal;

    public DiskStoreTests()
    {
        _file = _volume.Directory + "/Home/a.txt";
        _journal = _volume.Directory + "/System/journal.tmp";
    }

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void WriteAllBytes_ExistingFile_ReplacesItAndLeavesNoJournal()
    {
        _volume.Store.WriteAllBytes(Path("/Home/a.txt"), "old contents"u8);
        _volume.Store.WriteAllBytes(Path("/Home/a.txt"), "new"u8);

        Assert.Equal("new", File.ReadAllText(_file));
        Assert.False(File.Exists(_journal));
    }

    /// <summary>The power fails after each possible number of bytes of the journal: the old file stays.</summary>
    [Fact]
    public void Recover_JournalIsIncomplete_KeepsTheOldFile()
    {
        byte[] journal = new JournalEntry(Path("/Home/a.txt"), [.. "new"u8]).ToBytes();
        for (int length = 0; length < journal.Length; length++)
        {
            File.WriteAllText(_file, "old");
            File.WriteAllBytes(_journal, journal[..length]);

            _volume.Store.Recover();

            Assert.Equal("old", File.ReadAllText(_file));
            Assert.False(File.Exists(_journal));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ne")]
    [InlineData("old")]
    [InlineData("new")]
    public void Recover_JournalIsComplete_FinishesTheWrite(string? contentsAfterTheFailure)
    {
        if (contentsAfterTheFailure is not null)
        {
            File.WriteAllText(_file, contentsAfterTheFailure);
        }

        File.WriteAllBytes(_journal, new JournalEntry(Path("/Home/a.txt"), [.. "new"u8]).ToBytes());

        _volume.Store.Recover();

        Assert.Equal("new", File.ReadAllText(_file));
        Assert.False(File.Exists(_journal));
    }
}
