namespace TheSailOS.Core.Storage;

/// <summary>A stick or a disc in the machine, open or not.</summary>
/// <param name="Media">What the kernel has found.</param>
/// <param name="Format">How its files are kept.</param>
/// <param name="Name">What its owner has called it. No two have the same.</param>
/// <param name="Mounted">Where it is open, or <see langword="null"/>.</param>
public sealed record VolumeEntry(MediaInfo Media, MediaFormat Format, string Name, MountedVolume? Mounted)
{
    public bool IsOpen => Mounted is not null;

    public bool IsReadable => Format != MediaFormat.Unknown;

    /// <summary>Where its files are when it is open.</summary>
    public SailPath Path => VolumeTable.Directory.Combine(Name);
}
