using System.Text;

namespace TheSailOS.Core;

/// <summary>
/// The license of the system and those of everything in it. Whoever gives the system away has to give them too, so they are
/// inside. The texts are the files LICENSE and THIRD-PARTY-NOTICES.txt of the project.
/// </summary>
public static class Licenses
{
    public static IReadOnlyList<string> ReadLines() => [.. Read("LICENSE"), "", .. Read("THIRD-PARTY-NOTICES.txt")];

    private static string[] Read(string name)
    {
        using Stream stream = typeof(Licenses).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
    }
}
