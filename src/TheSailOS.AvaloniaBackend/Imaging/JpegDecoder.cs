using System.Buffers.Binary;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>
/// Reads JPEG files with 8 bits per colour: baseline and progressive, grey, YCbCr, RGB and CMYK. Photos are turned as
/// the camera was held. Other kinds (arithmetic, lossless, 12 bits) are as good as unknown on the web.
/// </summary>
internal sealed class JpegDecoder
{
    /// <summary>A damaged file could claim any size.</summary>
    private const long MaximumPixels = 64L * 1024 * 1024;
    private const int BlockSize = 64;

    private readonly byte[] _file;
    private readonly ushort[][] _quantization = new ushort[4][];
    private readonly JpegHuffmanTable?[] _dcTables = new JpegHuffmanTable?[4];
    private readonly JpegHuffmanTable?[] _acTables = new JpegHuffmanTable?[4];
    private JpegComponent[] _components = [];
    private int _width;
    private int _height;
    private int _blocksPerMcuX;
    private int _blocksPerMcuY;
    private int _restartInterval;
    private bool _isProgressive;

    /// <summary>What Adobe says about the colours: 0 for none changed, 1 for YCbCr, 2 for YCCK.</summary>
    private int? _adobeTransform;
    private int _orientation = 1;

    private JpegDecoder(byte[] file) => _file = file;

    public static ReadOnlySpan<byte> Signature => [0xFF, 0xD8, 0xFF];

    /// <exception cref="InvalidDataException">The file is damaged or of an unknown kind.</exception>
    public static PixelBuffer Decode(byte[] file)
    {
        var decoder = new JpegDecoder(file);
        decoder.ReadSegments();
        foreach (JpegComponent component in decoder._components)
        {
            component.Transform(decoder._quantization[component.QuantizationTable] ?? throw Damaged());
        }

        return Turn(decoder.CreatePicture(), decoder._orientation);
    }

    private static InvalidDataException Damaged() => new("The JPEG file is damaged.");

    private void ReadSegments()
    {
        int offset = 2;
        bool hasScan = false;
        while (TryReadMarker(ref offset, out int marker) && marker != 0xD9)
        {
            if (offset + 2 > _file.Length)
            {
                break;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(_file.AsSpan(offset));
            if (length < 2 || offset + length > _file.Length)
            {
                break;
            }

            ReadOnlySpan<byte> data = _file.AsSpan(offset + 2, length - 2);
            offset += length;
            switch (marker)
            {
                case 0xC0 or 0xC1 or 0xC2:
                    ReadFrame(data, marker == 0xC2);
                    break;
                case 0xC3 or (>= 0xC5 and <= 0xC7) or (>= 0xC9 and <= 0xCB) or (>= 0xCD and <= 0xCF):
                    throw new InvalidDataException("This kind of JPEG file is not supported.");
                case 0xC4:
                    ReadHuffmanTables(data);
                    break;
                case 0xDB:
                    ReadQuantizationTables(data);
                    break;
                case 0xDD when data.Length >= 2:
                    _restartInterval = BinaryPrimitives.ReadUInt16BigEndian(data);
                    break;
                case 0xE1:
                    _orientation = ExifOrientation.Read(data) ?? _orientation;
                    break;
                case 0xEE when data.Length >= 12 && data.StartsWith("Adobe"u8):
                    _adobeTransform = data[11];
                    break;
                case 0xDA:
                    offset = ReadScan(data, offset);
                    hasScan = true;
                    break;
            }
        }

        // A file that is cut off still shows what is there, as long as something is.
        if (!hasScan)
        {
            throw new InvalidDataException("The JPEG file has no picture in it.");
        }
    }

    private bool TryReadMarker(ref int offset, out int marker)
    {
        while (offset + 1 < _file.Length)
        {
            if (_file[offset] == 0xFF && _file[offset + 1] is not (0 or 0xFF) and var found)
            {
                offset += 2;
                if (found is >= 0xD0 and <= 0xD8 or 1)
                {
                    continue;
                }

                marker = found;
                return true;
            }

            offset++;
        }

        marker = 0;
        return false;
    }

    private void ReadFrame(ReadOnlySpan<byte> data, bool isProgressive)
    {
        if (_components.Length > 0 || data.Length < 6)
        {
            throw Damaged();
        }

        _isProgressive = isProgressive;
        _height = BinaryPrimitives.ReadUInt16BigEndian(data[1..]);
        _width = BinaryPrimitives.ReadUInt16BigEndian(data[3..]);
        int count = data[5];
        if (data[0] != 8 || count is not (1 or 3 or 4) || data.Length < 6 + (3 * count) || _width == 0 || _height == 0 || (long)_width * _height > MaximumPixels)
        {
            throw new InvalidDataException("The JPEG file has an unknown format or is too large.");
        }

        var components = new JpegComponent[count];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> part = data.Slice(6 + (3 * i), 3);
            (int horizontal, int vertical) = (part[1] >> 4, part[1] & 15);
            if (horizontal is 0 or > 4 || vertical is 0 or > 4 || part[2] > 3)
            {
                throw Damaged();
            }

            components[i] = new JpegComponent(part[0], horizontal, vertical, part[2]);
        }

        _blocksPerMcuX = components.Max(static component => component.Horizontal);
        _blocksPerMcuY = components.Max(static component => component.Vertical);
        int mcusPerRow = Divide(_width, 8 * _blocksPerMcuX);
        int mcuRows = Divide(_height, 8 * _blocksPerMcuY);
        foreach (JpegComponent component in components)
        {
            component.Allocate(
                Divide(_width * component.Horizontal, 8 * _blocksPerMcuX),
                Divide(_height * component.Vertical, 8 * _blocksPerMcuY),
                mcusPerRow * component.Horizontal,
                mcuRows * component.Vertical);
        }

        _components = components;
    }

    private static int Divide(int value, int divisor) => (value + divisor - 1) / divisor;

    private void ReadQuantizationTables(ReadOnlySpan<byte> data)
    {
        while (data.Length > 0)
        {
            int size = data[0] >> 4 == 0 ? 1 : 2;
            int index = data[0] & 15;
            if (index > 3 || data.Length < 1 + (BlockSize * size))
            {
                throw Damaged();
            }

            ushort[] table = new ushort[BlockSize];
            for (int i = 0; i < BlockSize; i++)
            {
                table[JpegComponent.ZigZag[i]] = size == 1 ? data[1 + i] : BinaryPrimitives.ReadUInt16BigEndian(data[(1 + (2 * i))..]);
            }

            _quantization[index] = table;
            data = data[(1 + (BlockSize * size))..];
        }
    }

    private void ReadHuffmanTables(ReadOnlySpan<byte> data)
    {
        while (data.Length > 0)
        {
            if (data.Length < 17)
            {
                throw Damaged();
            }

            int index = data[0] & 15;
            int count = 0;
            foreach (byte part in data.Slice(1, 16))
            {
                count += part;
            }

            if (index > 3 || count > 256 || data.Length < 17 + count)
            {
                throw Damaged();
            }

            var table = new JpegHuffmanTable(data.Slice(1, 16), data.Slice(17, count));
            (data[0] >> 4 == 0 ? _dcTables : _acTables)[index] = table;
            data = data[(17 + count)..];
        }
    }

    /// <returns>Where the next segment may begin.</returns>
    private int ReadScan(ReadOnlySpan<byte> data, int offset)
    {
        int count = data.Length > 0 ? data[0] : 0;
        if (_components.Length == 0 || count is 0 or > 4 || data.Length < 4 + (2 * count))
        {
            throw Damaged();
        }

        var parts = new JpegScanPart[count];
        for (int i = 0; i < count; i++)
        {
            int id = data[1 + (2 * i)];
            int tables = data[2 + (2 * i)];
            JpegComponent component = Array.Find(_components, component => component.Id == id) ?? throw Damaged();
            parts[i] = new JpegScanPart(component, _dcTables[(tables >> 4) & 3], _acTables[tables & 3]);
        }

        ReadOnlySpan<byte> rest = data[(1 + (2 * count))..];
        var scan = new JpegScan(_file, offset, parts, _isProgressive, rest[0], rest[1], rest[2] >> 4, rest[2] & 15);
        return scan.Read(_restartInterval);
    }

    private PixelBuffer CreatePicture()
    {
        var picture = new PixelBuffer(_width, _height);
        byte[][] rows = [.. _components.Select(_ => new byte[_width])];
        for (int y = 0; y < _height; y++)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                _components[i].ReadRow(y, rows[i], _blocksPerMcuX, _blocksPerMcuY);
            }

            Span<int> target = picture.Row(y);
            switch (rows)
            {
                case [var gray]:
                    for (int x = 0; x < target.Length; x++)
                    {
                        target[x] = Pack(gray[x], gray[x], gray[x]);
                    }

                    break;

                case [var first, var second, var third]:
                    bool isRgb = _adobeTransform == 0 || (_adobeTransform is null && _components is [{ Id: 'R' }, { Id: 'G' }, { Id: 'B' }]);
                    for (int x = 0; x < target.Length; x++)
                    {
                        target[x] = isRgb ? Pack(first[x], second[x], third[x]) : ToRgb(first[x], second[x], third[x]);
                    }

                    break;

                case [var first, var second, var third, var black]:
                    for (int x = 0; x < target.Length; x++)
                    {
                        int color = _adobeTransform == 2 ? ToRgb(first[x], second[x], third[x]) : Pack(first[x], second[x], third[x]);
                        target[x] = Darken(color, black[x]);
                    }

                    break;
            }
        }

        return picture;
    }

    private static int Pack(int red, int green, int blue) => unchecked((int)0xFF000000) | (red << 16) | (green << 8) | blue;

    private static int ToRgb(int luma, int blueness, int redness)
    {
        const int Half = 1 << 15;
        int light = (luma << 16) + Half;
        blueness -= 128;
        redness -= 128;
        return Pack(
            Clamp((light + (91881 * redness)) >> 16),
            Clamp((light - (22554 * blueness) - (46802 * redness)) >> 16),
            Clamp((light + (116130 * blueness)) >> 16));

        static int Clamp(int value) => Math.Clamp(value, 0, 255);
    }

    /// <summary>Files with four colours come from Adobe, which stores all of them inverted: 255 is no ink.</summary>
    private static int Darken(int color, int light) => Pack(
        ((color >> 16) & 255) * light / 255, ((color >> 8) & 255) * light / 255, (color & 255) * light / 255);

    private static PixelBuffer Turn(PixelBuffer source, int orientation)
    {
        if (orientation is < 2 or > 8)
        {
            return source;
        }

        bool isOnItsSide = orientation >= 5;
        int right = source.Width - 1;
        int bottom = source.Height - 1;
        var result = isOnItsSide ? new PixelBuffer(source.Height, source.Width) : new PixelBuffer(source.Width, source.Height);
        for (int y = 0; y < result.Height; y++)
        {
            Span<int> row = result.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                (int fromX, int fromY) = orientation switch
                {
                    2 => (right - x, y),
                    3 => (right - x, bottom - y),
                    4 => (x, bottom - y),
                    5 => (y, x),
                    6 => (y, bottom - x),
                    7 => (right - y, bottom - x),
                    _ => (right - y, x),
                };
                row[x] = source.Pixels[(fromY * source.Width) + fromX];
            }
        }

        return result;
    }
}
