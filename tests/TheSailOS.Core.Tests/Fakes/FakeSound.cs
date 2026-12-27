using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Tests.Fakes;

/// <summary>A sound card that keeps what it should play. It plays until <see cref="PlayAll"/> or a stop.</summary>
internal sealed class FakeSound : ISoundOutput
{
    public ISoundSource? Source { get; private set; }

    public int Started { get; private set; }

    public bool IsAvailable { get; set; } = true;

    public IReadOnlyList<string> Cards => IsAvailable ? ["pci:0000:00:1b.0", "pci:0000:01:00.1"] : [];

    /// <summary>The number of the card that was asked for last.</summary>
    public int Card { get; private set; }

    public bool IsPlaying => Source is not null;

    public bool TryStart(ISoundSource source, int card = 0, Action<Action>? run = null)
    {
        if (!IsAvailable || IsPlaying)
        {
            return false;
        }

        Source = source;
        Card = card;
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
