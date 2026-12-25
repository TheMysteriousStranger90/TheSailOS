using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>There are no system fonts: every font comes from the resources of the application.</summary>
internal sealed class FontManagerImpl : IFontManagerImpl
{
    public string GetDefaultFontFamilyName() => "fonts:Inter#Inter";

    public string[] GetInstalledFontFamilyNames(bool checkForUpdates = false) => [];

    public bool TryMatchCharacter(
        int codepoint,
        FontStyle fontStyle,
        FontWeight fontWeight,
        FontStretch fontStretch,
        string? familyName,
        CultureInfo? culture,
        [NotNullWhen(true)] out IPlatformTypeface? platformTypeface)
    {
        platformTypeface = null;
        return false;
    }

    public bool TryCreateGlyphTypeface(
        string familyName,
        FontStyle style,
        FontWeight weight,
        FontStretch stretch,
        [NotNullWhen(true)] out IPlatformTypeface? platformTypeface)
    {
        platformTypeface = null;
        return false;
    }

    public bool TryCreateGlyphTypeface(
        Stream stream, FontSimulations fontSimulations, [NotNullWhen(true)] out IPlatformTypeface? platformTypeface)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        platformTypeface = new PlatformTypeface(memory.ToArray(), fontSimulations);
        return true;
    }

    public bool TryGetFamilyTypefaces(string familyName, [NotNullWhen(true)] out IReadOnlyList<Typeface>? familyTypefaces)
    {
        familyTypefaces = null;
        return false;
    }
}
