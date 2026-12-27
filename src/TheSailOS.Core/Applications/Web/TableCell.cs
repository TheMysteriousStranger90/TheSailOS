namespace TheSailOS.Core.Applications.Web;

/// <param name="Element">The cell in the page.</param>
/// <param name="Column">Its first column.</param>
/// <param name="ColumnSpan">How many columns it covers.</param>
/// <param name="LastRow">The last row it reaches into.</param>
internal sealed record TableCell(HtmlNode Element, int Column, int ColumnSpan, int LastRow);
