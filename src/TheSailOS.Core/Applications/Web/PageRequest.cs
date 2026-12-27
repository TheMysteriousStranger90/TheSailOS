namespace TheSailOS.Core.Applications.Web;

/// <summary>What a page wants from the browser around it, after a click or from a script.</summary>
/// <param name="Kind">Which of the others count.</param>
public sealed record PageRequest(PageRequestKind Kind)
{
    public Uri? Address { get; init; }

    /// <summary>What is sent to the server, or <see langword="null"/> to only ask for the page.</summary>
    public string? Body { get; init; }

    public bool IsNewTab { get; init; }

    /// <summary>Whether it takes the place of the page before, so that there is no way back to that.</summary>
    public bool IsInPlace { get; init; }

    /// <summary>How many pages to move, or where to scroll.</summary>
    public double Place { get; init; }

    /// <summary>The element it is about, or <see langword="null"/>.</summary>
    public HtmlNode? Node { get; init; }

    /// <summary>Whether the reader has to change something in <see cref="Node"/> first.</summary>
    public bool IsWrong { get; init; }

    /// <summary>What a script wants to find again when its reader comes back.</summary>
    public string? State { get; init; }
}
