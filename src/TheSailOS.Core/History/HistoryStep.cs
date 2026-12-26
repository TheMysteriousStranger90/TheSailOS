namespace TheSailOS.Core.History;

/// <summary>Changes that belong together: they are taken back together.</summary>
/// <param name="Id">Rising. The moment before a step is named after it.</param>
/// <param name="Time">When it began.</param>
/// <param name="User">Who has done it.</param>
/// <param name="Kind">Why.</param>
/// <param name="Reference">The step it takes back, or 0.</param>
/// <param name="Changes">In their order.</param>
public sealed record HistoryStep(int Id, DateTimeOffset Time, string User, StepKind Kind, int Reference, IReadOnlyList<HistoryChange> Changes)
{
    /// <summary>A later step has taken it back.</summary>
    public bool IsUndone { get; internal set; }

    public bool IsSnapshot => Kind == StepKind.Normal && Changes is [{ Kind: ChangeKind.Snapshot }];
}
