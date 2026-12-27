namespace TheSailOS.Core.Applications.Web;

/// <summary>What a page can want from the browser around it.</summary>
public enum PageRequestKind
{
    /// <summary>Another page.</summary>
    Go,

    /// <summary>This page once more.</summary>
    Reload,

    /// <summary>Some pages back or forward.</summary>
    Move,

    /// <summary>Another address for the page that is there, without loading anything.</summary>
    Rename,

    /// <summary>To be scrolled.</summary>
    Scroll,

    /// <summary>The keys for a field.</summary>
    Focus,
}
