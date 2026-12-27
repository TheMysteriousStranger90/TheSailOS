namespace TheSailOS.Core.Sound;

/// <summary>A sound as signed 16-bit stereo, which is what the sound card plays.</summary>
public interface ISoundSource
{
    /// <summary>One of <see cref="SoundFormat.SampleRates"/>.</summary>
    int SampleRate { get; }

    /// <summary>Fills the span with whole frames of two samples, left and right.</summary>
    /// <returns>How many samples were written; 0 at the end.</returns>
    int Read(Span<short> samples);
}
