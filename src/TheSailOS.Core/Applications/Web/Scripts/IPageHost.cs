namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>The browser around a page, as <see cref="PageRuntime"/> sees it. All of it is called from threads that do not draw.</summary>
public interface IPageHost
{
    /// <summary>What is left for programs, in bytes.</summary>
    long FreeMemory { get; }

    /// <summary>Runs something on another thread.</summary>
    /// <exception cref="InvalidOperationException">There is no memory for one.</exception>
    void Start(Action work);

    /// <summary>The page looks different now and has to be laid out again soon.</summary>
    void NoteChange();

    /// <summary>The page wants something, such as another page.</summary>
    void Request(PageRequest request);

    /// <summary>Makes a layout at once, for a script that measures something.</summary>
    /// <returns>The layout, or <see langword="null"/> if there is no window.</returns>
    PageLayout? Lay();

    /// <summary>Asks the reader and waits for the answer.</summary>
    /// <returns>What was typed, an empty text for yes, or <see langword="null"/> for no.</returns>
    string? Ask(PageQuestion question, CancellationToken cancellation);

    /// <summary>Something for the log of the system. It never contains words of the page.</summary>
    void Log(string text);
}
