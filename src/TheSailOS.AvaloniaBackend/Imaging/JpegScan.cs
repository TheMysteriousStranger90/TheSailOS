namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>
/// One pass over the picture. A baseline file has one for everything, a progressive one several: first the rough
/// picture, then more frequencies and more exact ones.
/// </summary>
/// <param name="file">The whole file.</param>
/// <param name="offset">Where the codes begin.</param>
/// <param name="parts">The colours in this pass.</param>
/// <param name="isProgressive">Whether there are several passes.</param>
/// <param name="first">The first frequency in this pass.</param>
/// <param name="last">The last one.</param>
/// <param name="highBit">The bit the pass before has ended with, or 0 for the first one.</param>
/// <param name="lowBit">The bit this pass ends with.</param>
internal sealed class JpegScan(byte[] file, int offset, JpegScanPart[] parts, bool isProgressive, int first, int last, int highBit, int lowBit)
{
    private const int BlockSize = 64;

    private uint _bits;
    private int _bitCount;

    /// <summary>The codes are over: a marker follows, or the end of the file. Then there are only zeros.</summary>
    private bool _isAtMarker;

    /// <summary>This many blocks have nothing more.</summary>
    private int _emptyBlocks;

    /// <returns>Where the next marker may be.</returns>
    public int Read(int restartInterval)
    {
        if (!isProgressive)
        {
            (first, last, highBit, lowBit) = (0, BlockSize - 1, 0, 0);
        }
        else if (first > last || last >= BlockSize || lowBit > 13 || (first == 0 && last > 0) || (first > 0 && parts.Length > 1))
        {
            throw Damaged();
        }

        if (parts.Any(part => (first == 0 && highBit == 0 && part.DcTable is null) || (last > 0 && part.AcTable is null)))
        {
            throw Damaged();
        }

        // Alone a colour is stored without the blocks that only fill up; together all colours of a piece of the picture follow each other.
        bool isAlone = parts.Length == 1;
        JpegComponent leader = parts[0].Component;
        int columns = isAlone ? leader.Columns : leader.Stride / leader.Horizontal;
        int rows = isAlone ? leader.Rows : (leader.Rows + leader.Vertical - 1) / leader.Vertical;
        int untilRestart = restartInterval;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (restartInterval > 0 && untilRestart-- == 0)
                {
                    if (!Restart())
                    {
                        return offset;
                    }

                    untilRestart = restartInterval - 1;
                }

                if (isAlone)
                {
                    ReadBlock(parts[0], column, row);
                    continue;
                }

                foreach (JpegScanPart part in parts)
                {
                    JpegComponent component = part.Component;
                    for (int y = 0; y < component.Vertical; y++)
                    {
                        for (int x = 0; x < component.Horizontal; x++)
                        {
                            ReadBlock(part, (column * component.Horizontal) + x, (row * component.Vertical) + y);
                        }
                    }
                }
            }

            // The file is cut off, or the codes are damaged. What is there is shown.
            if (_isAtMarker && _bitCount <= 0 && offset >= file.Length)
            {
                break;
            }
        }

        return offset;
    }

    private static InvalidDataException Damaged() => new("The JPEG file is damaged.");

    /// <summary>Begins anew after a restart marker, so that a mistake does not spoil the whole picture.</summary>
    private bool Restart()
    {
        _bits = 0;
        _bitCount = 0;
        _isAtMarker = false;
        _emptyBlocks = 0;
        foreach (JpegScanPart part in parts)
        {
            part.Previous = 0;
        }

        while (offset + 1 < file.Length)
        {
            if (file[offset] == 0xFF && file[offset + 1] is >= 0xD0 and <= 0xD7)
            {
                offset += 2;
                return true;
            }

            // Another marker: this pass ends early.
            if (file[offset] == 0xFF && file[offset + 1] is not (0 or 0xFF))
            {
                return false;
            }

            offset++;
        }

        return false;
    }

    private void ReadBlock(JpegScanPart part, int column, int row)
    {
        Span<short> block = part.Component.Block(column, row);
        if (!isProgressive)
        {
            ReadFirstValue(part, block);
            ReadFrequencies(part.AcTable!, block, 1);
        }
        else if (first == 0)
        {
            if (highBit == 0)
            {
                ReadFirstValue(part, block);
            }
            else if (ReadBit() != 0)
            {
                block[0] |= (short)(1 << lowBit);
            }
        }
        else if (highBit == 0)
        {
            ReadFrequencies(part.AcTable!, block, first);
        }
        else
        {
            RefineFrequencies(part.AcTable!, block);
        }
    }

    private void ReadFirstValue(JpegScanPart part, Span<short> block)
    {
        int size = ReadCode(part.DcTable!);
        if (size > 15)
        {
            throw Damaged();
        }

        part.Previous += ReadSigned(size);
        block[0] = (short)(part.Previous << lowBit);
    }

    private void ReadFrequencies(JpegHuffmanTable table, Span<short> block, int start)
    {
        if (_emptyBlocks > 0)
        {
            _emptyBlocks--;
            return;
        }

        ReadOnlySpan<byte> order = JpegComponent.ZigZag;
        for (int i = start; i <= last; i++)
        {
            int code = ReadCode(table);
            int zeros = code >> 4;
            int size = code & 15;
            if (size == 0)
            {
                if (zeros == 15)
                {
                    i += 15;
                    continue;
                }

                // Only progressive files count further blocks here.
                _emptyBlocks = (1 << zeros) - 1 + (zeros > 0 ? ReadBits(zeros) : 0);
                return;
            }

            i += zeros;
            if (i > last)
            {
                throw Damaged();
            }

            block[order[i]] = (short)(ReadSigned(size) << lowBit);
        }
    }

    /// <summary>One more bit for the frequencies that are there, and new ones between them.</summary>
    private void RefineFrequencies(JpegHuffmanTable table, Span<short> block)
    {
        ReadOnlySpan<byte> order = JpegComponent.ZigZag;
        short bit = (short)(1 << lowBit);
        int i = first;
        if (_emptyBlocks == 0)
        {
            for (; i <= last; i++)
            {
                int code = ReadCode(table);
                int zeros = code >> 4;
                short added = 0;
                if ((code & 15) == 0)
                {
                    if (zeros < 15)
                    {
                        _emptyBlocks = (1 << zeros) + (zeros > 0 ? ReadBits(zeros) : 0);
                        break;
                    }
                }
                else
                {
                    added = ReadBit() != 0 ? bit : (short)-bit;
                }

                for (; i <= last; i++)
                {
                    ref short value = ref block[order[i]];
                    if (value != 0)
                    {
                        Refine(ref value, bit);
                    }
                    else if (zeros-- == 0)
                    {
                        value = added;
                        break;
                    }
                }
            }
        }

        if (_emptyBlocks > 0)
        {
            _emptyBlocks--;
            for (; i <= last; i++)
            {
                ref short value = ref block[order[i]];
                if (value != 0)
                {
                    Refine(ref value, bit);
                }
            }
        }
    }

    private void Refine(ref short value, short bit)
    {
        if (ReadBit() != 0 && (value & bit) == 0)
        {
            value += value > 0 ? bit : (short)-bit;
        }
    }

    private int ReadCode(JpegHuffmanTable table)
    {
        Fill();
        int quick = table.Quick[_bits >> (32 - JpegHuffmanTable.QuickBits)];
        if (quick != 0)
        {
            Skip(quick >> 8);
            return quick & 255;
        }

        for (int length = JpegHuffmanTable.QuickBits + 1; length <= 16; length++)
        {
            int value = table.Find((int)(_bits >> (32 - length)), length);
            if (value >= 0)
            {
                Skip(length);
                return value;
            }
        }

        throw Damaged();
    }

    private int ReadBits(int count)
    {
        Fill();
        int value = (int)(_bits >> (32 - count));
        Skip(count);
        return value;
    }

    private int ReadBit() => ReadBits(1);

    /// <summary>Numbers whose highest bit is 0 are negative.</summary>
    private int ReadSigned(int size)
    {
        if (size == 0)
        {
            return 0;
        }

        int value = ReadBits(size);
        return value < 1 << (size - 1) ? value - (1 << size) + 1 : value;
    }

    private void Skip(int count)
    {
        _bits <<= count;
        _bitCount -= count;
    }

    /// <summary>At least 25 bits are there afterwards, enough for a code or a number.</summary>
    private void Fill()
    {
        while (_bitCount <= 24)
        {
            uint next = 0;
            if (!_isAtMarker)
            {
                if (offset >= file.Length)
                {
                    _isAtMarker = true;
                }
                else if (file[offset] != 0xFF)
                {
                    next = file[offset++];
                }
                else if (offset + 1 < file.Length && file[offset + 1] == 0)
                {
                    next = 0xFF;
                    offset += 2;
                }
                else if (offset + 1 < file.Length && file[offset + 1] == 0xFF)
                {
                    offset++;
                    continue;
                }
                else
                {
                    _isAtMarker = true;
                }
            }

            _bitCount = Math.Max(_bitCount, 0);
            _bits |= next << (24 - _bitCount);
            _bitCount += 8;
        }
    }
}
