namespace TheSailOS.Core.Applications.Web;

/// <param name="Time">When the page was opened for the last time.</param>
/// <param name="Title">Its title.</param>
/// <param name="Address">Where it is.</param>
public sealed record PageVisit(DateTimeOffset Time, string Title, Uri Address);
