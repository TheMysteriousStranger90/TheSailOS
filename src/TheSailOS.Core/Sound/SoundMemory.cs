namespace TheSailOS.Core.Sound;

/// <summary>A sound file that is in memory as a whole.</summary>
internal sealed class SoundMemory(byte[] file) : ISoundData
{
    public long Length => file.Length;

    public bool IsBroken => false;

    public int Read(long offset, Span<byte> target)
    {
        int count = (int)Math.Clamp(file.Length - offset, 0, target.Length);
        file.AsSpan((int)Math.Min(offset, file.Length), count).CopyTo(target);
        return count;
    }

    public bool TryGet(long offset, Span<byte> target) => Read(offset, target) == target.Length;
}
