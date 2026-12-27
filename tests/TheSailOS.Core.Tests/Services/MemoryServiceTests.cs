using TheSailOS.Core.Services;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Services;

public sealed class MemoryServiceTests
{
    private const long Mebibyte = 1024 * 1024;

    private readonly FakeProbe _probe = new();
    private readonly MemoryService _service;
    private bool _isPlaying;
    private int _collections;

    public MemoryServiceTests() => _service = new MemoryService(_probe, () => _isPlaying, () => _collections++);

    [Fact]
    public void Check_LittleGarbage_DoesNothing()
    {
        _service.Check(20 * Mebibyte, Environment.TickCount64);

        Assert.Equal(0, _collections);
    }

    [Fact]
    public void Check_EnoughGarbage_CollectsOnceAndCountsAgain()
    {
        _service.Check(30 * Mebibyte, Environment.TickCount64);
        _service.Check(40 * Mebibyte, Environment.TickCount64);
        Assert.Equal(1, _collections);

        _service.Check(60 * Mebibyte, Environment.TickCount64);
        Assert.Equal(2, _collections);
    }

    [Fact]
    public void Check_WhileASoundPlays_WaitsForItsEnd()
    {
        _isPlaying = true;
        _service.Check(30 * Mebibyte, Environment.TickCount64);
        Assert.Equal(0, _collections);

        _isPlaying = false;
        _service.Check(30 * Mebibyte, Environment.TickCount64);
        Assert.Equal(1, _collections);
    }

    [Theory]
    [InlineData(30, 2000, 0)]
    [InlineData(30, 5000, 1)]
    [InlineData(60, 500, 0)]
    [InlineData(60, 2000, 1)]
    public void Check_WhileTheUserWorks_WaitsForABreak(long garbage, long quietMilliseconds, int expected)
    {
        _service.NoteActivity();

        _service.Check(garbage * Mebibyte, Environment.TickCount64 + quietMilliseconds);

        Assert.Equal(expected, _collections);
    }

    [Theory]
    [InlineData(100, 1000)]
    [InlineData(30, 20)]
    public void Check_WhenItCannotWait_CollectsInSpiteOfTheUser(long garbage, long free)
    {
        _probe.FreeMemory = free * Mebibyte;
        _isPlaying = true;
        _service.NoteActivity();

        _service.Check(garbage * Mebibyte, Environment.TickCount64);

        Assert.Equal(1, _collections);
    }
}
