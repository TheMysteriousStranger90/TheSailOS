namespace TheSailOS.Core.Sound;

/// <summary>The sound card. It plays one sound at a time.</summary>
public interface ISoundOutput
{
    bool IsAvailable { get; }

    bool IsPlaying { get; }

    /// <summary>Starts to play and returns at once.</summary>
    /// <returns>False if the card is busy or missing.</returns>
    bool TryStart(ISoundSource source);

    void StopPlaying();
}
