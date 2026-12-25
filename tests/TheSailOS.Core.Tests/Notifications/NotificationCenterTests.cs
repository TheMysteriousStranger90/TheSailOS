using TheSailOS.Core.Notifications;

namespace TheSailOS.Core.Tests.Notifications;

public sealed class NotificationCenterTests
{
    private readonly NotificationCenter _center = new(new FakeClock());

    [Fact]
    public void Add_Several_KeepsTheNewestFirstAndCountsThem()
    {
        _center.Add("one");
        _center.Add("two");

        Assert.Equal(["two", "one"], _center.Items.Select(item => item.Text));
        Assert.Equal(2, _center.UnreadCount);

        _center.MarkRead();
        Assert.Equal(0, _center.UnreadCount);
        Assert.Equal(2, _center.Items.Count);
    }

    [Fact]
    public void Add_WhenQuiet_ShowsOnlyImportantOnes()
    {
        var shown = new List<string>();
        _center.Shown += item => shown.Add(item.Text);
        _center.IsQuiet = true;

        _center.Add("a timer");
        _center.Add("the disk is full", isImportant: true);

        Assert.Equal(["the disk is full"], shown);
        Assert.Equal(2, _center.UnreadCount);
    }

    [Fact]
    public void Add_VeryMany_ForgetsTheOldest()
    {
        for (int i = 0; i < 200; i++)
        {
            _center.Add($"{i}");
        }

        Assert.Equal(50, _center.Items.Count);
        Assert.Equal(50, _center.UnreadCount);
        Assert.Equal("199", _center.Items[0].Text);
    }

    [Fact]
    public void Remove_Unread_CorrectsTheCount()
    {
        _center.Add("one");

        _center.Remove(_center.Items[0]);

        Assert.Empty(_center.Items);
        Assert.Equal(0, _center.UnreadCount);
    }
}
