namespace TheSailOS.Core.Applications;

/// <summary>A line of two texts that were compared.</summary>
/// <param name="State">In which of them it is.</param>
/// <param name="OldNumber">Its number in the old text from 1, or 0. For skipped lines how many they are.</param>
/// <param name="NewNumber">Its number in the new text, or 0.</param>
/// <param name="Text">The line.</param>
public sealed record ComparedLine(LineState State, int OldNumber, int NewNumber, string Text);
