namespace TheSailOS.Core.Sound;

/// <summary>The bytes of a sound file.</summary>
internal interface ISoundData
{
    long Length { get; }

    /// <summary>Whether the rest can never be read, because the file is gone.</summary>
    bool IsBroken { get; }

    /// <summary>Reads anywhere in the file and waits for the disk.</summary>
    /// <returns>How many bytes there were.</returns>
    int Read(long offset, Span<byte> target);

    /// <summary>Gives bytes that are in memory, without waiting. If they are not, they are fetched for the next time.</summary>
    bool TryGet(long offset, Span<byte> target);
}
