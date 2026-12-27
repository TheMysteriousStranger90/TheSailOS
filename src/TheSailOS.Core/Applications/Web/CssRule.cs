namespace TheSailOS.Core.Applications.Web;

/// <param name="Selector">Which elements it is for.</param>
/// <param name="Declarations">What it says about them.</param>
/// <param name="Order">Its place in all style sheets: the later one wins.</param>
/// <param name="IsOwn">Whether it comes from the page, not from the browser.</param>
internal sealed record CssRule(CssSelector Selector, CssDeclaration[] Declarations, int Order, bool IsOwn);
