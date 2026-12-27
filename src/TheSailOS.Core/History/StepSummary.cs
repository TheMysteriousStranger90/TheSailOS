using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>A step in a few words. The desktop and the shell put them into sentences.</summary>
/// <param name="Action">What it was.</param>
/// <param name="Subject">A path, the name of a setting, or the name of a snapshot. It may be empty.</param>
/// <param name="Target">Where something was moved to.</param>
/// <param name="Others">How many other files were changed too.</param>
public sealed record StepSummary(StepAction Action, string Subject, string Target, int Others)
{
    private const string PreferencesName = ".desktop";

    public static StepSummary Create(HistoryStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        // The directory of the trash is made together with the first file in it.
        HistoryChange change = step.Changes.FirstOrDefault(change => !change.IsAboutFiles || change.Kind == ChangeKind.Move || !IgnoreRules.IsTrash(change.Path))
            ?? step.Changes[0];
        int others = step.Changes.Count(other => other.IsAboutFiles && other != change && !IgnoreRules.IsTrash(other.Path));
        StepAction action = step.Kind switch
        {
            StepKind.Undo => StepAction.Undo,
            StepKind.Redo => StepAction.Redo,
            StepKind.Restore => StepAction.Restore,
            _ => GetAction(change),
        };

        // Whoever takes something back wants to read where it is now.
        bool isBack = step.Kind != StepKind.Normal || action == StepAction.Untrash;
        return change.Kind == ChangeKind.Move
            ? new StepSummary(action, isBack && !IsInTrash(change.Detail) ? change.Detail : change.Subject, change.Detail, others)
            : new StepSummary(action, change.Subject, "", others);
    }

    private static bool IsInTrash(string path) => IgnoreRules.IsTrash(SailPath.Parse(path).Parent);

    private static StepAction GetAction(HistoryChange change) => change.Kind switch
    {
        ChangeKind.Create => StepAction.Create,
        ChangeKind.Move when IsInTrash(change.Detail) => StepAction.Trash,
        ChangeKind.Move when IsInTrash(change.Subject) => StepAction.Untrash,
        ChangeKind.Move => change.Path.Parent == SailPath.Parse(change.Detail).Parent ? StepAction.Rename : StepAction.Move,
        ChangeKind.Delete or ChangeKind.DeleteDirectory => IsInTrash(change.Subject) ? StepAction.EmptyTrash : StepAction.Delete,
        ChangeKind.Setting => StepAction.Setting,
        ChangeKind.Snapshot => StepAction.Snapshot,
        _ => change.Path is { Name: PreferencesName, Segments.Count: 3 } ? StepAction.Preferences : StepAction.Write,
    };
}
