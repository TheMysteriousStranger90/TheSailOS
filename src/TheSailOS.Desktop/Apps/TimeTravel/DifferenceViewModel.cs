using System.Globalization;
using TheSailOS.Core.Applications;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A line of the comparison with today.</summary>
public sealed class DifferenceViewModel(ComparedLine line, AppTextSet texts)
{
    public bool IsAdded => line.State == LineState.Added;

    public bool IsRemoved => line.State == LineState.Removed;

    public bool IsSkipped => line.State == LineState.Skipped;

    public string Mark => IsAdded ? "+" : IsRemoved ? "−" : "";

    /// <summary>The number in the text of today, for removed lines in the old one.</summary>
    public string Number => IsSkipped ? "" : (line.NewNumber > 0 ? line.NewNumber : line.OldNumber).ToString(CultureInfo.InvariantCulture);

    public string Text => IsSkipped ? TextSet.Format(texts.LinesSkipped, line.OldNumber) : line.Text.Replace("\t", "    ", StringComparison.Ordinal);
}
