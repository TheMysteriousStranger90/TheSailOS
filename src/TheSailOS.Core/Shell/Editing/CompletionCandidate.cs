namespace TheSailOS.Core.Shell.Editing;

/// <param name="Text">What is inserted, with special characters escaped.</param>
/// <param name="Label">What is shown in the list.</param>
/// <param name="IsFinal">Whether a space follows; a directory is not final.</param>
public sealed record CompletionCandidate(string Text, string Label, bool IsFinal);
