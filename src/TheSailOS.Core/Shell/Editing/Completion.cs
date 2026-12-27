namespace TheSailOS.Core.Shell.Editing;

/// <summary>What Tab could put in the place of the word before the cursor.</summary>
/// <param name="Start">Where the word starts in the line.</param>
/// <param name="Candidates">The texts, ready to be inserted.</param>
public sealed record Completion(int Start, IReadOnlyList<CompletionCandidate> Candidates);
