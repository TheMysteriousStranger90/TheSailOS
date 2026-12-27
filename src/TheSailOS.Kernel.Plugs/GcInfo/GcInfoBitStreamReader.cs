#pragma warning disable IDE0130 // The name has to be the one of Cosmos.
namespace Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo;
#pragma warning restore IDE0130

/// <summary>
/// Stands for the type of the same name in Cosmos, which reads numbers of any number of bits. See <see cref="AllocContext"/>.
/// The numbers of variable length are made of pieces with one more bit that says whether another piece follows.
/// </summary>
internal unsafe struct GcInfoBitStreamReader
{
    private const int BitsPerWord = 64;

    private readonly ulong* _start;
    private readonly int _startPosition;
    private ulong* _word;

    /// <summary>How many bits of the word were read.</summary>
    private int _position;

    /// <summary>The bits of the word that are left.</summary>
    private ulong _rest;

    public GcInfoBitStreamReader(byte* start)
    {
        _start = _word = (ulong*)((nuint)start & ~(nuint)(sizeof(ulong) - 1));
        _position = _startPosition = (int)((nuint)start % sizeof(ulong)) * 8;
        _rest = *_word >> _position;
    }

    /// <summary>How many bits were read.</summary>
    public readonly long Position => ((_word - _start) * BitsPerWord) + _position - _startPosition;

    public bool ReadFlag() => Read(1) != 0;

    /// <param name="count">From 1 to 64.</param>
    public ulong Read(int count)
    {
        ulong result = _rest;
        int missing = _position + count - BitsPerWord;
        if (missing > 0)
        {
            int had = count - missing;
            _word++;
            result = (had == 0 ? 0 : result) | (*_word << had);
            _rest = missing == BitsPerWord ? 0 : *_word >> missing;
            _position = missing;
        }
        else
        {
            _rest = count == BitsPerWord ? 0 : _rest >> count;
            _position += count;
        }

        return result & (ulong.MaxValue >> (BitsPerWord - count));
    }

    /// <param name="size">The bits of a piece.</param>
    public uint ReadUnsigned(int size)
    {
        // Each further piece is added with XOR to a bit of the one before, which saves the encoder a bit.
        ulong more = 1UL << size;
        ulong result = Read(size + 1);
        if ((result & more) == 0)
        {
            return (uint)result;
        }

        ulong rest = more;
        for (int shift = size; ; shift += size)
        {
            ulong piece = Read(size + 1);
            rest ^= (piece & (more - 1)) << shift;
            if ((piece & more) == 0)
            {
                return (uint)(result ^ rest);
            }
        }
    }

    /// <param name="size">The bits of a piece.</param>
    public int ReadSigned(int size)
    {
        ulong more = 1UL << size;
        ulong result = 0;
        for (int shift = 0; ; shift += size)
        {
            ulong piece = Read(size + 1);
            result |= (piece & (more - 1)) << shift;
            if ((piece & more) == 0)
            {
                int unused = BitsPerWord - shift - size;
                return (int)((long)(result << unused) >> unused);
            }
        }
    }
}
