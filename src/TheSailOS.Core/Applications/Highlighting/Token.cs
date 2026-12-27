namespace TheSailOS.Core.Applications.Highlighting;

/// <param name="Start">The first character in the line.</param>
/// <param name="Length">How many characters.</param>
/// <param name="Kind">What it is.</param>
public readonly record struct Token(int Start, int Length, TokenKind Kind);
