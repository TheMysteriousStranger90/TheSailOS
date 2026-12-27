using TheSailOS.Core.Applications.Web.Scripts;

namespace TheSailOS.Core.Packages.Ui;

/// <summary>The window of a package, as <see cref="PackageApp"/> sees it. All of it is called from the thread of the package.</summary>
public interface IAppHost
{
    /// <summary>Whether the desktop is dark.</summary>
    bool IsDark { get; }

    /// <summary>Shows what the window contains now.</summary>
    void Show(AppElement root);

    void SetTitle(string title);

    /// <summary>A part should get the keys.</summary>
    void Focus(int id);

    /// <summary>Asks the user and waits for the answer: a text, an empty one for yes, or <see langword="null"/> for no.</summary>
    string? Ask(PageQuestion question, CancellationToken cancellation);

    /// <summary>The package has made a mistake, but goes on.</summary>
    void Report(string message);

    /// <summary>The package has ended.</summary>
    /// <param name="message">Why, or <see langword="null"/> if it wanted to.</param>
    void Close(string? message);
}
