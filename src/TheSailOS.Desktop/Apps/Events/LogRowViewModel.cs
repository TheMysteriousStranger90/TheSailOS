using TheSailOS.Core.Logging;

namespace TheSailOS.Desktop.Apps.Events;

/// <param name="Event">What happened.</param>
/// <param name="LevelText">How serious it is, in the language of the user.</param>
public sealed record LogRowViewModel(LogEvent Event, string LevelText)
{
    public bool IsWarning => Event.Level == EventLevel.Warning;

    public bool IsError => Event.Level == EventLevel.Error;
}
