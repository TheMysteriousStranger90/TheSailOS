using TheSailOS.Core.History;

namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A place on the timeline.</summary>
/// <param name="Id">The step before which the moment is, as <see cref="TimeMachine"/> counts, or <see cref="TimeMachine.Now"/>.</param>
/// <param name="Time">When it was, or <see langword="null"/> for the beginning and for now.</param>
/// <param name="Step">What was done right before.</param>
/// <param name="Version">The version of the file, if the timeline shows only one.</param>
public sealed record Moment(int Id, DateTimeOffset? Time, HistoryStep? Step, FileVersion? Version)
{
    public bool IsNow => Id == TimeMachine.Now;
}
