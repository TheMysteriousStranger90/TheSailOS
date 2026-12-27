namespace TheSailOS.Core.Storage.Boot;

/// <summary>
/// The first sectors of a disk, from which a BIOS starts. The disc of TheSailOS begins with those of the boot loader, so that
/// it also starts from a stick; the same ones are right for a disk whose first partition begins later.
/// </summary>
public static class BootSector
{
    public const int SectorSize = 512;

    /// <summary>The sectors of the boot loader, the first one included.</summary>
    public const int Count = 64;

    /// <summary>Where a disk has its number and its table of partitions, and the time somebody may have written there.</summary>
    private static readonly (int Start, int Length)[] s_kept = [(218, 6), (440, 70)];

    /// <summary>Whether sectors begin with the boot loader Limine.</summary>
    public static bool IsLoader(ReadOnlySpan<byte> sectors) =>
        sectors.Length >= SectorSize && sectors[3..].StartsWith("LIMINE"u8) && sectors[SectorSize - 2] == 0x55 && sectors[SectorSize - 1] == 0xAA;

    /// <summary>Puts the boot loader in front of a disk and keeps its partitions.</summary>
    /// <param name="loader">The first <see cref="Count"/> sectors of the disc.</param>
    /// <param name="current">The first sector of the disk.</param>
    /// <returns>The sectors to write.</returns>
    public static byte[] Join(ReadOnlySpan<byte> loader, ReadOnlySpan<byte> current)
    {
        if (!IsLoader(loader) || loader.Length != Count * SectorSize || current.Length < SectorSize)
        {
            throw new ArgumentException("These are not the sectors of a boot loader and of a disk.");
        }

        byte[] sectors = loader.ToArray();
        foreach ((int start, int length) in s_kept)
        {
            current.Slice(start, length).CopyTo(sectors.AsSpan(start));
        }

        return sectors;
    }
}
