namespace TheSailOS.Core.Sound;

/// <summary>The sound cards. One of them plays one sound at a time.</summary>
public interface ISoundOutput
{
    /// <summary>Where the cards are, for example <c>pci:0000:00:1b.0</c>, always in the same order.</summary>
    IReadOnlyList<string> Cards { get; }

    bool IsPlaying { get; }

    /// <summary>Starts to play and returns at once.</summary>
    /// <param name="source">The sound.</param>
    /// <param name="card">The number of the card. If there is no such card, the first one plays.</param>
    /// <param name="run">Runs something on a thread of its own. Cosmos would make a new one for each sound and never free its stack.</param>
    /// <returns>False if the card is busy or missing.</returns>
    bool TryStart(ISoundSource source, int card, Action<Action> run);

    void StopPlaying();
}
