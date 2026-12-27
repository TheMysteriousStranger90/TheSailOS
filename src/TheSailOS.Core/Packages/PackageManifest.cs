using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Packages;

/// <summary>What a package says about itself, in its file <c>package.txt</c>: lines such as <c>name = counter</c>.</summary>
/// <param name="Name">How the system calls it: small letters, digits and lines.</param>
/// <param name="Version">Such as <c>1.2.0</c>.</param>
/// <param name="Kind">What it is.</param>
public sealed record PackageManifest(string Name, Version Version, PackageKind Kind)
{
    public const string FileName = "package.txt";
    private const int MaximumText = 300;
    private const int MaximumPermissions = 30;

    /// <summary>The name for people.</summary>
    public string Title { get; init; } = "";

    /// <summary>The name in other languages, by <c>ru</c> or <c>it</c>.</summary>
    public IReadOnlyDictionary<string, string> Titles { get; init; } = new Dictionary<string, string>();

    public string Description { get; init; } = "";

    public string Author { get; init; } = "";

    /// <summary>The script it begins with.</summary>
    public string Main { get; init; } = "main.lua";

    /// <summary>The name of an outline of the desktop.</summary>
    public string Icon { get; init; } = "Package";

    public int Width { get; init; } = 480;

    public int Height { get; init; } = 400;

    /// <summary>What it asks for.</summary>
    public IReadOnlyList<PackageRight> Permissions { get; init; } = [];

    /// <exception cref="InvalidDataException">It makes no sense. The message says in which line.</exception>
    public static PackageManifest Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var titles = new Dictionary<string, string>();
        var permissions = new List<PackageRight>();
        string[] lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);
            string key = equals < 0 ? "" : line[..equals].Trim();
            string value = line[(equals + 1)..].Trim();
            if (key.Length == 0 || value.Length > MaximumText || value.Any(char.IsControl))
            {
                throw Wrong(i, "it has to look like 'name = value'");
            }

            if (key.Equals("allow", StringComparison.OrdinalIgnoreCase))
            {
                if (!PackageRight.TryParse(value, out PackageRight? permission))
                {
                    throw Wrong(i, $"'{value}' is no permission");
                }

                if (!permissions.Contains(permission))
                {
                    permissions.Add(permission);
                }
            }
            else if (key.StartsWith("title.", StringComparison.OrdinalIgnoreCase))
            {
                titles[key["title.".Length..]] = value;
            }
            else if (!values.TryAdd(key, value))
            {
                throw Wrong(i, $"'{key}' is there twice");
            }
        }

        string name = values.GetValueOrDefault("name") ?? throw new InvalidDataException($"{FileName} has no name.");
        if (!IsValidName(name))
        {
            throw new InvalidDataException($"'{name}' cannot be the name of a package: small letters, digits and '-', at most 30.");
        }

        if (!Version.TryParse(values.GetValueOrDefault("version") ?? "1.0", out Version? version))
        {
            throw new InvalidDataException("The version has to look like 1.0 or 1.2.3.");
        }

        if (!Enum.TryParse(values.GetValueOrDefault("type") ?? "command", ignoreCase: true, out PackageKind kind) || !Enum.IsDefined(kind))
        {
            throw new InvalidDataException("The type has to be 'command' or 'app'.");
        }

        if (permissions.Count > MaximumPermissions)
        {
            throw new InvalidDataException("The package wants too many permissions.");
        }

        string main = values.GetValueOrDefault("main") ?? "main.lua";
        return !main.Split('/').All(SailPath.IsValidName)
            ? throw new InvalidDataException($"'{main}' cannot be the name of a script.")
            : new PackageManifest(name, version, kind)
            {
                Title = values.GetValueOrDefault("title") is { Length: > 0 } title ? title : name,
                Titles = titles,
                Description = values.GetValueOrDefault("description") ?? "",
                Author = values.GetValueOrDefault("author") ?? "",
                Main = main,
                Icon = values.GetValueOrDefault("icon") ?? "Package",
                Width = ReadSize(values, "width", 480),
                Height = ReadSize(values, "height", 400),
                Permissions = permissions,
            };
    }

    public string GetTitle(string language) => Titles.GetValueOrDefault(language) ?? Title;

    internal static bool IsValidName(string name) =>
        name.Length is > 0 and <= 30 && char.IsAsciiLetterLower(name[0]) && name.All(static letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter == '-');

    private static int ReadSize(Dictionary<string, string> values, string key, int usual) =>
        int.TryParse(values.GetValueOrDefault(key), NumberStyles.None, CultureInfo.InvariantCulture, out int size) ? Math.Clamp(size, 200, 1600) : usual;

    private static InvalidDataException Wrong(int line, string reason) => new($"{FileName}, line {line + 1}: {reason}.");
}
