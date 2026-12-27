using System.Globalization;
using TheSailOS.Core.History;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

/// <summary>Steps and times as the commands of the time machine write them.</summary>
internal static class StepText
{
    public static string Describe(HistoryStep step)
    {
        StepSummary summary = StepSummary.Create(step);
        string others = summary.Others > 0 ? $" and {summary.Others} more" : "";
        return summary.Action switch
        {
            StepAction.Create => $"created {summary.Subject}{others}",
            StepAction.Write => $"changed {summary.Subject}{others}",
            StepAction.Delete => $"deleted {summary.Subject}{others}",
            StepAction.Rename => $"renamed {summary.Subject} to {summary.Target[(summary.Target.LastIndexOf('/') + 1)..]}",
            StepAction.Move => $"moved {summary.Subject} to {summary.Target}{others}",
            StepAction.Trash => $"put {summary.Subject} into the trash{others}",
            StepAction.Untrash => $"took {summary.Subject} out of the trash{others}",
            StepAction.EmptyTrash => $"deleted from the trash{others}",
            StepAction.Setting => $"changed the setting {summary.Subject}",
            StepAction.Preferences => "changed the settings of the desktop",
            StepAction.Snapshot => summary.Subject.Length > 0 ? $"snapshot \"{summary.Subject}\"" : "snapshot",
            StepAction.Undo => $"took back step {step.Reference}{Of(summary, others)}",
            StepAction.Redo => $"did step {step.Reference} again{Of(summary, others)}",
            _ => $"restored {summary.Subject}{others}",
        };
    }

    public static string FormatTime(DateTimeOffset time, TimeProvider clock) =>
        TimeZoneInfo.ConvertTime(time, clock.LocalTimeZone).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static string Of(StepSummary summary, string others) => summary.Subject.Length > 0 ? $": {summary.Subject}{others}" : "";
}
