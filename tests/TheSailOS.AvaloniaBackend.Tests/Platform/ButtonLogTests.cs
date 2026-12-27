using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.AvaloniaBackend.Tests.Platform;

public sealed class ButtonLogTests
{
    [Fact]
    public void TryTake_SeveralClicks_GivesThemInTheirOrder()
    {
        var log = new ButtonLog();
        log.Record(1, 1, PointerButtons.None);
        log.Record(5, 5, PointerButtons.Left);
        log.Record(6, 5, PointerButtons.Left);
        log.Record(7, 5, PointerButtons.None);
        log.Record(7, 5, PointerButtons.Right);

        Assert.Equal([(5, 5, PointerButtons.Left), (7, 5, PointerButtons.None), (7, 5, PointerButtons.Right)], TakeAll(log));
        Assert.Empty(TakeAll(log));
    }

    [Fact]
    public void Record_NobodyReadsForALongTime_StartsAgainLater()
    {
        var log = new ButtonLog();
        for (int i = 1; i <= 1000; i++)
        {
            log.Record(i, 0, i % 2 == 0 ? PointerButtons.None : PointerButtons.Left);
        }

        Assert.Equal(64, TakeAll(log).Count);
        log.Record(3, 3, PointerButtons.Middle);
        Assert.Equal([(3, 3, PointerButtons.Middle)], TakeAll(log));
    }

    [Fact]
    public void Clear_AfterClicks_ForgetsThemAndGoesOn()
    {
        var log = new ButtonLog();
        log.Record(1, 1, PointerButtons.Left);
        log.Record(1, 1, PointerButtons.None);

        log.Clear();
        log.Record(2, 2, PointerButtons.Right);

        Assert.Equal([(2, 2, PointerButtons.Right)], TakeAll(log));
    }

    [Fact]
    public void Record_WhileAnotherThreadReads_LosesNothing()
    {
        const int Clicks = 20_000;
        var log = new ButtonLog();
        int seen = 0;
        var reader = new Thread(() =>
        {
            while (seen < Clicks)
            {
                if (log.TryTake(out (int X, int Y, PointerButtons Buttons) change))
                {
                    Assert.Equal(++seen, change.X);
                }
            }
        });
        reader.Start();
        for (int i = 1; i <= Clicks; i++)
        {
            // Not faster than the reader can follow, as with a real mouse.
            SpinWait.SpinUntil(() => i - Volatile.Read(ref seen) < 60);
            log.Record(i, 0, i % 2 == 0 ? PointerButtons.None : PointerButtons.Left);
        }

        Assert.True(reader.Join(TimeSpan.FromSeconds(10)));
        Assert.Equal(Clicks, seen);
    }

    private static List<(int X, int Y, PointerButtons Buttons)> TakeAll(ButtonLog log)
    {
        var result = new List<(int, int, PointerButtons)>();
        while (log.TryTake(out (int X, int Y, PointerButtons Buttons) change))
        {
            result.Add(change);
        }

        return result;
    }
}
