using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Storage;

public sealed class SpaceMeterTests : IDisposable
{
    private const ulong Mebibyte = 1024 * 1024;

    private readonly TemporaryVolume _volume = new();
    private readonly FakeDisks _disks = new() { FreeSpace = 200 * Mebibyte };
    private readonly SpaceMeter _meter;

    public SpaceMeterTests() => _meter = new SpaceMeter(_volume.Store, _disks);

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void GetFree_ManyPieces_AsksTheDiskOnce()
    {
        Assert.Equal(200 * Mebibyte, _meter.GetFree(Mebibyte));

        for (int i = 0; i < 20; i++)
        {
            _volume.Store.Append(SailPath.Parse("/a.bin"), new byte[Mebibyte]);
            Assert.InRange(_meter.GetFree(Mebibyte), 170 * Mebibyte, 200 * Mebibyte - (ulong)(i + 1) * Mebibyte);
        }

        Assert.Equal(1, _disks.SpaceRequests);
    }

    [Fact]
    public void GetFree_PerhapsTooLittle_AsksTheDiskAgain()
    {
        _meter.GetFree(Mebibyte);
        _disks.FreeSpace = 190 * Mebibyte;

        Assert.Equal(190 * Mebibyte, _meter.GetFree(150 * Mebibyte));
    }

    [Fact]
    public void GetRecent_AfterWriting_SubtractsIt()
    {
        _meter.Count();
        _volume.Store.WriteDirectly(SailPath.Parse("/a.bin"), new byte[Mebibyte]);

        Assert.InRange(_meter.GetRecent().Free, 198 * Mebibyte, 199 * Mebibyte);
        Assert.Equal(1, _disks.SpaceRequests);
    }
}
