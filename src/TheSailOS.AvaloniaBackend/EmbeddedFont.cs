namespace TheSailOS.AvaloniaBackend;

/// <summary>A font family in the resources of an assembly.</summary>
/// <param name="Folder">Where its files are, for example <c>avares://Assembly/Assets/Fonts</c>.</param>
/// <param name="Family">Its name.</param>
public sealed record EmbeddedFont(Uri Folder, string Family);
