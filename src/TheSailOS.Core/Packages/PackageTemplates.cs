namespace TheSailOS.Core.Packages;

/// <summary>The beginnings of new packages. Each one works, so that its author can change something that runs.</summary>
public static class PackageTemplates
{
    public static IReadOnlyList<string> Names { get; } = ["command", "app", "game"];

    /// <exception cref="ArgumentException">There is no such one.</exception>
    internal static (string Manifest, string Main) Get(string template, string name, string author)
    {
        if (!Names.Contains(template))
        {
            throw new ArgumentException($"There is no template '{template}'. Choose one of: {string.Join(", ", Names)}.");
        }

        string title = char.ToUpperInvariant(name[0]) + name[1..].Replace('-', ' ');
        return (Read(template + ".txt").Replace("{name}", name, StringComparison.Ordinal).Replace("{title}", title, StringComparison.Ordinal).Replace("{author}", author, StringComparison.Ordinal), Read(template + ".lua"));
    }

    private static string Read(string file)
    {
        using Stream stream = typeof(PackageTemplates).Assembly.GetManifestResourceStream("Template." + file)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
