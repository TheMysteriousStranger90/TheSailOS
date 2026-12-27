using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>Where the contents of a file at some moment can be found.</summary>
/// <param name="Current">The file on the disk that still has them, or <see langword="null"/>.</param>
/// <param name="Hash">The kept contents, or nothing.</param>
/// <param name="Size">How many bytes of them were there.</param>
/// <param name="Checksum">What these bytes must be, or nothing if it is not known.</param>
internal sealed record PastContents(SailPath? Current, string Hash, long Size, string Checksum = "")
{
    public bool IsLost => Current is null && Hash.Length == 0;
}
