namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>How long frames take, from the start of the drawing pass until the frame is on the screen.</summary>
public sealed class FrameStatistics
{
    public int Count { get; private set; }

    public double LastMilliseconds { get; private set; }

    public double MaxMilliseconds { get; private set; }

    public double AverageMilliseconds => Count == 0 ? 0 : TotalMilliseconds / Count;

    private double TotalMilliseconds { get; set; }

    public void Reset()
    {
        Count = 0;
        LastMilliseconds = 0;
        MaxMilliseconds = 0;
        TotalMilliseconds = 0;
    }

    internal void Add(TimeSpan duration)
    {
        Count++;
        LastMilliseconds = duration.TotalMilliseconds;
        MaxMilliseconds = Math.Max(MaxMilliseconds, LastMilliseconds);
        TotalMilliseconds += LastMilliseconds;
    }
}
