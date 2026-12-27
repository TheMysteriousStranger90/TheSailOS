namespace TheSailOS.Desktop.Shell;

/// <summary>Says for a moment which virtual desktop is shown now. Without windows nothing else would tell that something has happened.</summary>
/// <param name="Title">Its name.</param>
/// <param name="Text">The windows on it, or how one gets there.</param>
public sealed record WorkspaceNotice(string Title, string Text);
