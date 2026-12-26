using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.Core.Applications;
using TheSailOS.Core.Applications.Drawing;
using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Paint;

/// <summary>Reads PNG and JPEG files, writes PNG files, and makes the bitmaps that Avalonia shows.</summary>
internal static class PictureFile
{
    private static readonly Vector s_dpi = new(96, 96);

    /// <exception cref="InvalidDataException">The picture is too large, or this is none.</exception>
    public static Picture Read(byte[] file, string tooLarge)
    {
        // Looking at the size first saves the memory for a picture that is too large.
        if (PictureSize.Read(file) is { } found && Math.Max(found.Width, found.Height) > Picture.MaximumSize)
        {
            throw new InvalidDataException(tooLarge);
        }

        using var stream = new MemoryStream(file);
        using WriteableBitmap bitmap = WriteableBitmap.Decode(stream);
        PixelSize size = bitmap.PixelSize;
        int[] pixels = new int[size.Width * size.Height];
        using (ILockedFramebuffer buffer = bitmap.Lock())
        {
            for (int row = 0; row < size.Height; row++)
            {
                Marshal.Copy(buffer.Address + (row * buffer.RowBytes), pixels, row * size.Width, size.Width);
            }
        }

        // The paper is white, and nothing on it is transparent.
        for (int i = 0; i < pixels.Length; i++)
        {
            int missing = 255 - ((pixels[i] >> 24) & 0xFF);
            if (missing > 0)
            {
                pixels[i] = unchecked(pixels[i] + (missing * 0x01010101));
            }
        }

        return new Picture(size.Width, size.Height, pixels);
    }

    /// <summary>What was painted over a photo becomes a PNG file next to it. The photo stays as it is.</summary>
    public static SailPath GetSavePath(SailPath path) =>
        Path.GetExtension(path.Name).ToUpperInvariant() is ".JPG" or ".JPEG" ? path.Parent.Combine(Path.GetFileNameWithoutExtension(path.Name) + ".png") : path;

    public static byte[] Write(int width, int height, int[] pixels)
    {
        using WriteableBitmap bitmap = CreateBitmap(width, height);
        Copy(pixels, width, new PixelArea(0, 0, width, height), bitmap);
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }

    public static WriteableBitmap CreateBitmap(int width, int height) => new(new PixelSize(width, height), s_dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);

    /// <summary>Copies a part of a picture to the same place in a bitmap.</summary>
    public static void Copy(ReadOnlySpan<int> pixels, int width, PixelArea area, WriteableBitmap bitmap)
    {
        using ILockedFramebuffer buffer = bitmap.Lock();
        int[] line = new int[area.Width];
        for (int row = area.Top; row < area.Bottom; row++)
        {
            pixels.Slice((row * width) + area.Left, area.Width).CopyTo(line);
            Marshal.Copy(line, 0, buffer.Address + (row * buffer.RowBytes) + (area.Left * sizeof(int)), line.Length);
        }
    }
}
