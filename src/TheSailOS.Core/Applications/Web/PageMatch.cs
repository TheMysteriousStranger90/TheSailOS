namespace TheSailOS.Core.Applications.Web;

/// <summary>A piece of a text that was found.</summary>
/// <param name="Fragment">Where it stands.</param>
/// <param name="Start">The first character.</param>
/// <param name="Length">How many characters.</param>
public sealed record PageMatch(PageFragment Fragment, int Start, int Length);
