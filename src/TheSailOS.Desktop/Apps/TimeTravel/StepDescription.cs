using TheSailOS.Core.History;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A step as a sentence in the language of the user.</summary>
internal static class StepDescription
{
    /// <param name="step">The step.</param>
    /// <param name="texts">The language.</param>
    /// <param name="shortenPath">Makes a path easier to read.</param>
    public static string Create(HistoryStep step, AppTextSet texts, Func<string, string> shortenPath)
    {
        StepSummary summary = StepSummary.Create(step);
        string subject = summary.Subject.StartsWith('/') ? shortenPath(summary.Subject) : summary.Subject;
        string target = summary.Action == StepAction.Rename ? summary.Target[(summary.Target.LastIndexOf('/') + 1)..] : shortenPath(summary.Target);
        string text = TextSet.Format(texts.StepActions[(int)summary.Action], subject, target).TrimEnd(' ', ':');
        return summary.Others > 0 ? TextSet.Format(texts.AndMore, text, summary.Others) : text;
    }
}
