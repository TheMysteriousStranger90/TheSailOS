using System.Xml.Linq;

namespace TheSailOS.Core.Tests;

public sealed class LicensesTests
{
    /// <summary>What a package is called in the notices, if it is not its name.</summary>
    private static readonly Dictionary<string, string> s_names = new()
    {
        ["BouncyCastle.Cryptography"] = "Bouncy Castle",
        ["Cosmos.Kernel"] = "Cosmos gen3",
    };

    /// <summary>Whoever adds a package or takes a newer one has to look at its license.</summary>
    [Fact]
    public void Notices_EveryPackageOfTheSystem_IsInThemWithItsVersion()
    {
        string root = FindRoot();
        string notices = string.Join('\n', Licenses.ReadLines());
        XDocument packages = XDocument.Load(Path.Combine(root, "Directory.Packages.props"));
        string cosmos = packages.Descendants("CosmosVersion").Single().Value;

        (string Name, string Version)[] used =
        [
            .. packages.Descendants("PackageVersion")
                .Select(package => (Name: package.Attribute("Include")!.Value, Version: package.Attribute("Version")!.Value.Trim('[', ']').Replace("$(CosmosVersion)", cosmos, StringComparison.Ordinal)))
                .Where(package => IsInTheSystem(root, package.Name)),
        ];

        Assert.True(used.Length >= 6);
        Assert.All(used, package => Assert.Contains($"{Shorten(package.Name)} {package.Version}", notices, StringComparison.Ordinal));
        Assert.Contains("Copyright (c) 2024 Bohdan Harabadzhyu", notices, StringComparison.Ordinal);
    }

    private static string Shorten(string name) =>
        s_names.GetValueOrDefault(name) ?? (name.StartsWith("Cosmos.Kernel", StringComparison.Ordinal) ? "Cosmos gen3" : name.Split(".Fonts")[0].Split(".Themes")[0]);

    private static bool IsInTheSystem(string root, string package) =>
        Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Any(file => File.ReadAllText(file).Contains($"<PackageReference Include=\"{package}\"", StringComparison.Ordinal))
        && !package.Contains(".Build.", StringComparison.Ordinal);

    private static string FindRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "Directory.Packages.props")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("The project was not found.");
    }
}
