using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Tests.Fakes;

/// <summary>A sound card that keeps what it should play. It plays until <see cref="PlayAll"/> or a stop.</summary>
internal sealed class FakeSound : ISoundOutput
{
    public ISoundSource? Source { get; private set; }

    public int Started { get; private set; }

    public bool IsAvailable { get; set; } = true;

    public bool IsPlaying => Source is not null;

    public bool TryStart(ISoundSource source)
    {
        if (!IsAvailable || IsPlaying)
        {
            return false;
        }

        Source = source;
        Started++;
        return true;
    }

    public void StopPlaying() => Source = null;

    public short[] PlayAll()
    {
        var samples = new List<short>();
        short[] buffer = new short[256];
        for (int count = Source!.Read(buffer); count > 0; count = Source.Read(buffer))
        {
            samples.AddRange(buffer.Take(count));
        }

        Source = null;
        return [.. samples];
    }
}
