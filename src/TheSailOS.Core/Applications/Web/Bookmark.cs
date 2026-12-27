namespace TheSailOS.Core.Applications.Web;

/// <param name="Title">What the user calls it.</param>
/// <param name="Address">Where it is.</param>
public sealed record Bookmark(string Title, Uri Address);
