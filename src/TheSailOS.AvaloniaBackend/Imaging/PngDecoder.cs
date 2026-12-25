using System.Buffers.Binary;
using System.IO.Compression;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>Reads PNG files of every colour type and depth, interlaced or not. Colours with 16 bits keep the upper 8.</summary>
internal sealed class PngDecoder
{
    /// <summary>A larger picture would not fit into the memory of the kernel, and a damaged file could claim any size.</summary>
    private const long MaximumPixels = 64L * 1024 * 1024;
    private const int Gray = 0;
    private const int Rgb = 2;
    private const int Indexed = 3;
    private const int GrayAlpha = 4;
    private const int RgbAlpha = 6;

    /// <summary>First column, first row, column step and row step of the seven passes.</summary>
    private static readonly (int Left, int Top, int StepX, int StepY)[] s_passes =
        [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];

    private readonly byte[] _file;
    private readonly uint[] _palette = new uint[256];
    private int _width;
    private int _height;
    private int _depth;
    private int _colorType;
    private bool _isInterlaced;

    /// <summary>The colour that means transparent, for images without an alpha channel.</summary>
    private int[]? _transparent;

    private PngDecoder(byte[] file) => _file = file;

    private int Channels => _colorType switch
    {
        Gray or Indexed => 1,
        GrayAlpha => 2,
        Rgb => 3,
        _ => 4,
    };

    public static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static PixelBuffer Decode(byte[] file)
    {
        var decoder = new PngDecoder(file);
        using var compressed = new MemoryStream();
        decoder.ReadChunks(compressed);
        compressed.Position = 0;
        try
        {
            return decoder.ReadPixels(compressed);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("The PNG file is cut off.", exception);
        }
    }

    private void ReadChunks(MemoryStream compressed)
    {
        int offset = Signature.Length;
        while (offset + 12 <= _file.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(_file.AsSpan(offset));
            if (length < 0 || length > _file.Length - offset - 12)
            {
                throw new InvalidDataException("The PNG file is cut off.");
            }

            ReadOnlySpan<byte> type = _file.AsSpan(offset + 4, 4);
            ReadOnlySpan<byte> data = _file.AsSpan(offset + 8, length);
            offset += length + 12;

            if (type.SequenceEqual("IHDR"u8))
            {
                ReadHeader(data);
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                for (int i = 0; i < Math.Min(256, length / 3); i++)
                {
                    _palette[i] = Pack(data[3 * i], data[(3 * i) + 1], data[(3 * i) + 2], 255);
                }
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                ReadTransparency(data);
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                compressed.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }
        }

        if (_width == 0 || compressed.Length == 0)
        {
            throw new InvalidDataException("The PNG file has no picture in it.");
        }
    }

    private void ReadHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < 13)
        {
            throw new InvalidDataException("The PNG header is too short.");
        }

        _width = BinaryPrimitives.ReadInt32BigEndian(data);
        _height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
        _depth = data[8];
        _colorType = data[9];
        _isInterlaced = data[12] == 1;

        bool isKnown = _colorType switch
        {
            Gray => _depth is 1 or 2 or 4 or 8 or 16,
            Indexed => _depth is 1 or 2 or 4 or 8,
            Rgb or GrayAlpha or RgbAlpha => _depth is 8 or 16,
            _ => false,
        };
        if (!isKnown || _width <= 0 || _height <= 0 || (long)_width * _height > MaximumPixels)
        {
            throw new InvalidDataException("The PNG file has an unknown format or is too large.");
        }
    }

    private void ReadTransparency(ReadOnlySpan<byte> data)
    {
        if (_colorType == Indexed)
        {
            for (int i = 0; i < Math.Min(256, data.Length); i++)
            {
                _palette[i] = PixelMath.Scale(_palette[i], data[i]);
            }
        }
        else if (_colorType is Gray or Rgb && data.Length >= 2 * Channels)
        {
            _transparent = new int[Channels];
            for (int i = 0; i < _transparent.Length; i++)
            {
                _transparent[i] = BinaryPrimitives.ReadUInt16BigEndian(data[(2 * i)..]);
            }
        }
    }

    private PixelBuffer ReadPixels(MemoryStream compressed)
    {
        var result = new PixelBuffer(_width, _height);
        using var stream = new ZLibStream(compressed, CompressionMode.Decompress);
        foreach ((int left, int top, int stepX, int stepY) in _isInterlaced ? s_passes : [(0, 0, 1, 1)])
        {
            int columns = (_width - left + stepX - 1) / stepX;
            int rows = (_height - top + stepY - 1) / stepY;
            if (columns > 0 && rows > 0)
            {
                ReadPass(stream, result, left, top, stepX, stepY, columns, rows);
            }
        }

        return result;
    }

    private void ReadPass(Stream stream, PixelBuffer result, int left, int top, int stepX, int stepY, int columns, int rows)
    {
        int bitsPerPixel = Channels * _depth;
        int rowLength = ((columns * bitsPerPixel) + 7) / 8;
        int distance = Math.Max(1, bitsPerPixel / 8);
        byte[] previous = new byte[rowLength];
        byte[] current = new byte[rowLength];
        Span<byte> filter = stackalloc byte[1];

        for (int row = 0; row < rows; row++)
        {
            stream.ReadExactly(filter);
            stream.ReadExactly(current);
            Unfilter(filter[0], current, previous, distance);

            Span<int> target = result.Row(top + (row * stepY));
            for (int column = 0; column < columns; column++)
            {
                target[left + (column * stepX)] = (int)GetPixel(current, column);
            }

            (previous, current) = (current, previous);
        }
    }

    /// <summary>Each byte was stored as the difference to a guess made from its neighbours.</summary>
    private static void Unfilter(byte filter, byte[] current, byte[] previous, int distance)
    {
        for (int i = 0; i < current.Length; i++)
        {
            int left = i >= distance ? current[i - distance] : 0;
            int above = previous[i];
            int corner = i >= distance ? previous[i - distance] : 0;
            current[i] += (byte)(filter switch
            {
                0 => 0,
                1 => left,
                2 => above,
                3 => (left + above) / 2,
                4 => Paeth(left, above, corner),
                _ => throw new InvalidDataException("The PNG file is damaged."),
            });
        }

        static int Paeth(int left, int above, int corner)
        {
            int guess = left + above - corner;
            int toLeft = Math.Abs(guess - left);
            int toAbove = Math.Abs(guess - above);
            int toCorner = Math.Abs(guess - corner);
            return toLeft <= toAbove && toLeft <= toCorner ? left : toAbove <= toCorner ? above : corner;
        }
    }

    private uint GetPixel(byte[] row, int column)
    {
        int first = column * Channels;
        if (_colorType == Indexed)
        {
            return _palette[GetSample(row, first)];
        }

        int red = GetSample(row, first);
        int green = _colorType is Rgb or RgbAlpha ? GetSample(row, first + 1) : red;
        int blue = _colorType is Rgb or RgbAlpha ? GetSample(row, first + 2) : red;
        bool isTransparent = _transparent is [var gray] ? red == gray
            : _transparent is [var r, var g, var b] && red == r && green == g && blue == b;
        int alpha = isTransparent ? 0
            : _colorType == GrayAlpha ? ToByte(GetSample(row, first + 1))
            : _colorType == RgbAlpha ? ToByte(GetSample(row, first + 3))
            : 255;
        return Pack(ToByte(red), ToByte(green), ToByte(blue), alpha);
    }

    private int GetSample(byte[] row, int index)
    {
        if (_depth == 16)
        {
            return (row[2 * index] << 8) | row[(2 * index) + 1];
        }

        if (_depth == 8)
        {
            return row[index];
        }

        int bit = index * _depth;
        return (row[bit / 8] >> (8 - _depth - (bit % 8))) & ((1 << _depth) - 1);
    }

    private int ToByte(int sample) => _depth switch
    {
        16 => sample >> 8,
        8 => sample,
        _ => sample * 255 / ((1 << _depth) - 1),
    };

    private static uint Pack(int red, int green, int blue, int alpha) =>
        PixelMath.Scale(0xFF000000u | ((uint)red << 16) | ((uint)green << 8) | (uint)blue, (uint)alpha);
}
