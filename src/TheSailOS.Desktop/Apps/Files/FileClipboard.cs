using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>Files that were copied or cut.</summary>
/// <param name="Paths">What.</param>
/// <param name="IsCut">They move when they are pasted.</param>
public sealed record FileClipboard(IReadOnlyList<SailPath> Paths, bool IsCut);
