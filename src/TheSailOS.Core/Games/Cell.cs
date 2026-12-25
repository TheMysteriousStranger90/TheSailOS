namespace TheSailOS.Core.Games;

/// <summary>A place on a board, counted from the top left corner.</summary>
public readonly record struct Cell(int Column, int Row);
