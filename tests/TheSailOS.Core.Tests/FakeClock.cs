namespace TheSailOS.Core.Tests;

internal sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
