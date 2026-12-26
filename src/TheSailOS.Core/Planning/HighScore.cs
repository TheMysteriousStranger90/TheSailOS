namespace TheSailOS.Core.Planning;

/// <param name="Game">The name of the game and, if it has some, of the level.</param>
/// <param name="Points">Points, or seconds in games against the clock.</param>
/// <param name="Date">When it was reached.</param>
public sealed record HighScore(string Game, int Points, DateOnly Date);
