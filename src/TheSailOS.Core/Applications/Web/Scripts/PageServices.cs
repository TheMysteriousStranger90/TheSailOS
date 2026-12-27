using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>What the pages of one user share.</summary>
/// <param name="Cookies">The cookies, or <see langword="null"/> if the user wants none.</param>
/// <param name="Storage">What scripts keep.</param>
/// <param name="Languages">For servers, such as <c>it,en;q=0.7</c>.</param>
/// <param name="Zone">How far the clock of the user is from UTC.</param>
public sealed record PageServices(CookieJar? Cookies, PageStorage Storage, string Languages, TimeSpan Zone);
