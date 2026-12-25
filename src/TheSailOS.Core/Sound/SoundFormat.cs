namespace TheSailOS.Core.Sound;

internal static class SoundFormat
{
    public const int Channels = 2;

    /// <summary>Used when a file has a rate the sound card does not know.</summary>
    public const int DefaultSampleRate = 48000;

    /// <summary>The rates of HD Audio that are common in files.</summary>
    public static IReadOnlyList<int> SampleRates { get; } = [8000, 11025, 16000, 22050, 32000, 44100, 48000, 88200, 96000, 176400, 192000];
}
