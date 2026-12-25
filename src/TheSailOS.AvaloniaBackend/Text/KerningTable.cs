using System.Buffers.Binary;
using Avalonia.Media.Fonts;
using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>
/// The distances of letter pairs such as "AV", from the GPOS table of a font or from the older kern table.
/// Offsets in a damaged font lead to 0 instead of an exception.
/// </summary>
internal sealed class KerningTable
{
    private const int PairAdjustment = 2;
    private const int Extension = 9;
    private const int HorizontalAdvance = 0x0004;

    private readonly ReadOnlyMemory<byte> _table;
    private readonly Dictionary<uint, short> _cache = [];

    /// <summary>For GPOS: the places of the subtables, one list for each lookup.</summary>
    private readonly List<List<int>> _lookups = [];
    private readonly Dictionary<uint, short> _pairs = [];

    public KerningTable(IPlatformTypeface typeface)
    {
        if (typeface.TryGetTable(OpenTypeTag.Parse("GPOS"), out _table))
        {
            ReadLookups();
        }

        if (_lookups.Count == 0 && typeface.TryGetTable(OpenTypeTag.Parse("kern"), out ReadOnlyMemory<byte> kern))
        {
            ReadOldTable(kern.Span);
        }
    }

    /// <returns>What is added to the width of the left glyph, in units of the font.</returns>
    public short Get(ushort left, ushort right)
    {
        uint pair = ((uint)left << 16) | right;
        if (_lookups.Count == 0)
        {
            return _pairs.GetValueOrDefault(pair);
        }

        if (!_cache.TryGetValue(pair, out short result))
        {
            foreach (List<int> subtables in _lookups)
            {
                foreach (int subtable in subtables)
                {
                    if (TryGet(subtable, left, right, out short value))
                    {
                        result += value;
                        break;
                    }
                }
            }

            _cache.Add(pair, result);
        }

        return result;
    }

    private static ushort U16(ReadOnlySpan<byte> data, int offset) =>
        offset >= 0 && offset + 2 <= data.Length ? BinaryPrimitives.ReadUInt16BigEndian(data[offset..]) : (ushort)0;

    private ushort U16(int offset) => U16(_table.Span, offset);

    /// <summary>Collects the pair adjustments that belong to the feature "kern".</summary>
    private void ReadLookups()
    {
        int features = U16(6);
        int lookups = U16(8);
        var used = new SortedSet<int>();
        for (int i = 0; i < U16(features); i++)
        {
            int record = features + 2 + (6 * i);
            if (record + 6 <= _table.Length && _table.Span.Slice(record, 4).SequenceEqual("kern"u8))
            {
                int feature = features + U16(record + 4);
                for (int j = 0; j < U16(feature + 2); j++)
                {
                    used.Add(U16(feature + 4 + (2 * j)));
                }
            }
        }

        foreach (int index in used.Where(index => index < U16(lookups)))
        {
            int lookup = lookups + U16(lookups + 2 + (2 * index));
            int type = U16(lookup);
            var subtables = new List<int>();
            for (int i = 0; i < U16(lookup + 4); i++)
            {
                int subtable = lookup + U16(lookup + 6 + (2 * i));
                int subtableType = type;
                if (type == Extension)
                {
                    subtableType = U16(subtable + 2);
                    subtable += (U16(subtable + 4) << 16) | U16(subtable + 6);
                }

                if (subtableType == PairAdjustment)
                {
                    subtables.Add(subtable);
                }
            }

            if (subtables.Count > 0)
            {
                _lookups.Add(subtables);
            }
        }
    }

    private bool TryGet(int subtable, ushort left, ushort right, out short value)
    {
        value = 0;
        int covered = GetCoverageIndex(subtable + U16(subtable + 2), left);
        if (covered < 0)
        {
            return false;
        }

        int firstFormat = U16(subtable + 4);
        int firstSize = 2 * int.PopCount(firstFormat);
        int recordSize = firstSize + (2 * int.PopCount(U16(subtable + 6)));

        // The advance comes after the two placements, as far as they are there.
        int advance = (firstFormat & HorizontalAdvance) != 0 ? 2 * int.PopCount(firstFormat & (HorizontalAdvance - 1)) : -1;

        int record;
        if (U16(subtable) == 1)
        {
            int set = subtable + U16(subtable + 10 + (2 * covered));
            record = FindPair(set, right, recordSize + 2);
            if (record < 0)
            {
                return false;
            }

            record += 2;
        }
        else
        {
            int leftClass = GetClass(subtable + U16(subtable + 8), left);
            int rightClass = GetClass(subtable + U16(subtable + 10), right);
            record = subtable + 16 + (((leftClass * U16(subtable + 14)) + rightClass) * recordSize);
        }

        value = advance < 0 ? (short)0 : (short)U16(record + advance);
        return true;
    }

    private int FindPair(int set, ushort right, int recordSize)
    {
        int low = 0;
        int high = U16(set) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int record = set + 2 + (middle * recordSize);
            int glyph = U16(record);
            if (glyph == right)
            {
                return record;
            }

            (low, high) = glyph < right ? (middle + 1, high) : (low, middle - 1);
        }

        return -1;
    }

    private int GetCoverageIndex(int coverage, ushort glyph)
    {
        bool isList = U16(coverage) == 1;
        int low = 0;
        int high = U16(coverage + 2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int record = coverage + 4 + (middle * (isList ? 2 : 6));
            int first = U16(record);
            int last = isList ? first : U16(record + 2);
            if (glyph >= first && glyph <= last)
            {
                return isList ? middle : U16(record + 4) + glyph - first;
            }

            (low, high) = glyph > last ? (middle + 1, high) : (low, middle - 1);
        }

        return -1;
    }

    private int GetClass(int definition, ushort glyph)
    {
        if (U16(definition) == 1)
        {
            int index = glyph - U16(definition + 2);
            return index >= 0 && index < U16(definition + 4) ? U16(definition + 6 + (2 * index)) : 0;
        }

        int low = 0;
        int high = U16(definition + 2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int record = definition + 4 + (6 * middle);
            if (glyph >= U16(record) && glyph <= U16(record + 2))
            {
                return U16(record + 4);
            }

            (low, high) = glyph > U16(record + 2) ? (middle + 1, high) : (low, middle - 1);
        }

        return 0;
    }

    private void ReadOldTable(ReadOnlySpan<byte> table)
    {
        int subtable = 4;
        for (int i = 0; i < U16(table, 2); i++)
        {
            int length = U16(table, subtable + 2);
            int coverage = U16(table, subtable + 4);

            // Format 0, horizontal, not a minimum and not across the line.
            if ((coverage & 0xFF07) == 0x0001)
            {
                for (int pair = 0; pair < U16(table, subtable + 6); pair++)
                {
                    int record = subtable + 14 + (6 * pair);
                    _pairs[((uint)U16(table, record) << 16) | U16(table, record + 2)] = (short)U16(table, record + 4);
                }
            }

            subtable += length;
        }
    }
}
