using Avalonia.Media.Imaging;
using TheSailOS.Core.Applications;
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
        return Decode(data) ?? throw new InvalidDataException(desktop.Context.Texts.Settings.PictureTooLarge);
    }

    /// <returns><see langword="null"/> for a picture that is too large. Looking at its size first saves the memory for it.</returns>
    /// <exception cref="InvalidDataException">This is no picture.</exception>
    public static Bitmap? Decode(byte[] data)
    {
        if (PictureSize.Read(data) is { } size && (long)size.Width * size.Height > MaximumPixels)
        {
            return null;
        }

        using var stream = new MemoryStream(data);
        return new Bitmap(stream);
    }
}
