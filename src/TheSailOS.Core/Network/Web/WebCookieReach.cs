namespace TheSailOS.Core.Network.Web;

/// <summary>Whether a cookie is told when somebody comes from the page of another site.</summary>
public enum WebCookieReach
{
    /// <summary>Never.</summary>
    Strict,

    /// <summary>When they have followed a link, but not when a form was sent.</summary>
    Lax,

    /// <summary>Always.</summary>
    None,
}
