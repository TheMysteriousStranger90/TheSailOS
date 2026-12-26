using System.Buffers.Binary;
using Avalonia.Media.Imaging;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>Reads pictures with the rights of the user.</summary>
internal static class PictureLoader
{
    /// <summary>A picture may take four bytes for each of them.</summary>
    private const int MaximumPixels = 2560 * 1600;

    /// <summary>Takes a while; not for the UI thread.</summary>
    /// <exception cref="InvalidDataException">The file is no picture, or too large.</exception>
    public static Bitmap Load(DesktopViewModel desktop, SailPath path)
    {
        byte[] data = desktop.Context.Runtime.System.Files.ReadAllBytes(desktop.Session.Identity, path);

        // Width and height stand at fixed places in a PNG file. Looking at them first saves the memory for a picture that is too large.
        if (data.Length > 24
            && (ulong)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16)) * BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20)) > MaximumPixels)
        {
            throw new InvalidDataException(desktop.Context.Texts.Settings.PictureTooLarge);
        }

        using var stream = new MemoryStream(data);
        return new Bitmap(stream);
    }
}
