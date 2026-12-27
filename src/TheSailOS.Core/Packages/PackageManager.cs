using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Packages;

/// <summary>
/// The packages of each user, in <c>~/.packages</c>. They belong to one user and have never more rights than that one, so
/// nobody needs an administrator. All changes are steps of the time machine: <c>undo</c> brings a package back.
/// </summary>
public sealed class PackageManager(FileService files, CommandRegistry commands)
{
    /// <summary>What the file of a package ends with.</summary>
    public const string FileEnding = ".sailpkg";
    private const string DirectoryName = ".packages";
    private const string DataName = ".data";
    private const int MaximumFiles = 300;
    private const int MaximumSize = 16 * 1024 * 1024;

    private readonly PackageGrantList _grants = new(files);

    /// <summary>Rises when packages come, go, or get other permissions.</summary>
    public int Revision => _grants.Revision;

    public static bool IsPackage(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.EndsWith(FileEnding, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads a package, from its file or from a directory where somebody writes one.</summary>
    /// <exception cref="InvalidDataException">It is no package.</exception>
    public PackageDraft Read(ShellSession session, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(path);

        var contents = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        long size = 0;
        if (files.GetEntry(session.Identity, path).IsDirectory)
        {
            ReadDirectory(path, "");
        }
        else
        {
            ArchiveReader.Read(files.OpenReader(session.Identity, path), (entry, stream) =>
            {
                if (!entry.IsDirectory)
                {
                    Require(entry.Size);
                    using var copy = new MemoryStream();
                    CopyLimited(stream!, copy);
                    Add(entry.Path, copy.ToArray());
                }
            });
        }

        // Many programs put the directory itself into the archive.
        string first = contents.Keys.FirstOrDefault()?.Split('/')[0] + "/";
        if (!contents.ContainsKey(PackageManifest.FileName) && contents.Keys.All(name => name.StartsWith(first, StringComparison.OrdinalIgnoreCase)))
        {
            contents = contents.ToDictionary(pair => pair.Key[first.Length..], static pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        PackageManifest manifest = contents.TryGetValue(PackageManifest.FileName, out byte[]? text)
            ? PackageManifest.Parse(Encoding.UTF8.GetString(text))
            : throw new InvalidDataException($"{path.Name} is no package: it has no {PackageManifest.FileName}.");
        return contents.ContainsKey(manifest.Main)
            ? new PackageDraft(manifest, contents)
            : throw new InvalidDataException($"The package has no {manifest.Main}.");

        void ReadDirectory(SailPath directory, string prefix)
        {
            foreach (FileEntry entry in files.List(session.Identity, directory).Where(static entry => !entry.IsHidden))
            {
                if (entry.IsDirectory)
                {
                    ReadDirectory(entry.Path, prefix + entry.Name + "/");
                }
                else
                {
                    Require(entry.Size);
                    Add(prefix + entry.Name, files.ReadAllBytes(session.Identity, entry.Path));
                }
            }
        }

        void Require(long more)
        {
            if (size + more > MaximumSize || contents.Count >= MaximumFiles)
            {
                throw new InvalidDataException($"The package is too large. It may have {MaximumFiles} files and {MaximumSize / (1024 * 1024)} MiB.");
            }
        }

        void Add(string name, byte[] file)
        {
            size += file.Length;
            contents[name] = file;
        }

        // What an archive says about its size need not be true.
        void CopyLimited(Stream from, MemoryStream to)
        {
            byte[] buffer = new byte[16 * 1024];
            while (from.Read(buffer) is var count and > 0)
            {
                Require(to.Length + count);
                to.Write(buffer, 0, count);
            }
        }
    }

    /// <summary>Puts a package where the user can start it. One with the same name is replaced, and what it has written stays.</summary>
    /// <param name="session">Whose package it will be.</param>
    /// <param name="draft">The package.</param>
    /// <param name="granted">What the user allows.</param>
    /// <exception cref="IOException">A command of the system has this name.</exception>
    public InstalledPackage Install(ShellSession session, PackageDraft draft, IReadOnlyList<PackageRight> granted)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(draft);

        PackageManifest manifest = draft.Manifest;
        if (manifest.Kind == PackageKind.Command && commands.TryGet(manifest.Name, out _))
        {
            throw new IOException($"The system has a command '{manifest.Name}' already.");
        }

        // Nobody can allow what was not asked for: the list of the user was made from the same package.
        PackageRight[] allowed = [.. manifest.Permissions.Where(granted.Contains)];
        SailPath home = GetHome(session);
        SailPath directory = home.Combine(manifest.Name);
        files.InOneStep(session.Identity, () =>
        {
            MakeDirectory(session, home);
            if (Exists(session, directory))
            {
                files.Delete(session.Identity, directory);
            }

            files.CreateDirectory(session.Identity, directory);
            foreach ((string name, byte[] contents) in draft.Files)
            {
                SailPath target = SailPath.Parse(name, directory);
                MakeDirectories(session, directory, target.Parent);
                files.WriteAllBytes(session.Identity, target, contents);
            }

            MakeDirectory(session, home.Combine(DataName));
            MakeDirectory(session, home.Combine(DataName).Combine(manifest.Name));
            _grants.Change(session, all => [.. all.Where(grant => grant.Name != manifest.Name), new PackageGrant(manifest.Name, allowed)]);
        });
        return new InstalledPackage(manifest, directory, allowed);
    }

    /// <summary>All packages of a user, by their names. A damaged one is left out.</summary>
    public IReadOnlyList<InstalledPackage> List(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        SailPath home = GetHome(session);
        if (!Exists(session, home))
        {
            return [];
        }

        IReadOnlyList<PackageGrant> grants = _grants.Load(session);
        return
        [
            .. files.List(session.Identity, home).Where(static entry => entry.IsDirectory && !entry.IsHidden)
                .Select(entry => Load(session, entry.Path, grants)).OfType<InstalledPackage>().OrderBy(static package => package.Name, StringComparer.Ordinal),
        ];
    }

    public InstalledPackage? Find(ShellSession session, string name)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(name);
        SailPath home = GetHome(session);
        return PackageManifest.IsValidName(name) && Exists(session, home.Combine(name)) ? Load(session, home.Combine(name), _grants.Load(session)) : null;
    }

    /// <summary>Allows or forbids something the package has asked for.</summary>
    public InstalledPackage SetGranted(ShellSession session, InstalledPackage package, IReadOnlyList<PackageRight> granted)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageRight[] allowed = [.. package.Manifest.Permissions.Where(granted.Contains)];
        _grants.Change(session, all => [.. all.Where(grant => grant.Name != package.Name), new PackageGrant(package.Name, allowed)]);
        return package with { Granted = allowed };
    }

    /// <param name="session">Whose package it is.</param>
    /// <param name="package">The package.</param>
    /// <param name="withData">Whether what it has written goes too.</param>
    public void Remove(ShellSession session, InstalledPackage package, bool withData)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(package);
        files.InOneStep(session.Identity, () =>
        {
            files.Delete(session.Identity, package.Directory);
            if (withData && Exists(session, package.DataDirectory))
            {
                files.Delete(session.Identity, package.DataDirectory);
            }

            _grants.Change(session, all => all.Where(grant => grant.Name != package.Name));
        });
    }

    /// <summary>Reads the script a package begins with.</summary>
    public string ReadMain(ShellSession session, InstalledPackage package)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(package);
        return Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, SailPath.Parse(package.Manifest.Main, package.Directory)));
    }

    /// <summary>Makes the file of a package from a directory.</summary>
    /// <returns>The new file, next to the directory.</returns>
    public SailPath Pack(ShellSession session, SailPath directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        PackageDraft draft = Read(session, directory);
        SailPath target = directory.Parent.Combine($"{draft.Manifest.Name}-{draft.Manifest.Version}{FileEnding}");
        files.WriteAllBytes(session.Identity, target, ZipWriter.Write(draft.Files.OrderBy(static pair => pair.Key != PackageManifest.FileName).ThenBy(static pair => pair.Key, StringComparer.Ordinal)));
        return target;
    }

    /// <summary>Writes the beginning of a new package that works already.</summary>
    /// <param name="session">Who writes one.</param>
    /// <param name="parent">Where its directory will be.</param>
    /// <param name="name">Its name.</param>
    /// <param name="template">One of <see cref="PackageTemplates.Names"/>.</param>
    public SailPath Create(ShellSession session, SailPath parent, string name, string template)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(name);
        if (!PackageManifest.IsValidName(name))
        {
            throw new ArgumentException($"'{name}' cannot be the name of a package: small letters, digits and '-', at most 30.");
        }

        (string manifest, string main) = PackageTemplates.Get(template, name, session.UserName);
        SailPath directory = parent.Combine(name);
        files.InOneStep(session.Identity, () =>
        {
            files.CreateDirectory(session.Identity, directory);
            files.WriteAllBytes(session.Identity, directory.Combine(PackageManifest.FileName), Encoding.UTF8.GetBytes(manifest));
            files.WriteAllBytes(session.Identity, directory.Combine("main.lua"), Encoding.UTF8.GetBytes(main));
        });
        return directory;
    }

    private static SailPath GetHome(ShellSession session) => session.Account.HomeDirectory.Combine(DirectoryName);

    private InstalledPackage? Load(ShellSession session, SailPath directory, IReadOnlyList<PackageGrant> grants)
    {
        try
        {
            PackageManifest manifest = PackageManifest.Parse(Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, directory.Combine(PackageManifest.FileName))));
            IReadOnlyList<PackageRight> granted = grants.FirstOrDefault(grant => grant.Name == directory.Name)?.Permissions ?? [];
            return manifest.Name == directory.Name ? new InstalledPackage(manifest, directory, [.. manifest.Permissions.Where(granted.Contains)]) : null;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private bool Exists(ShellSession session, SailPath path)
    {
        try
        {
            files.GetEntry(session.Identity, path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private void MakeDirectory(ShellSession session, SailPath path)
    {
        if (!Exists(session, path))
        {
            files.CreateDirectory(session.Identity, path);
        }
    }

    private void MakeDirectories(ShellSession session, SailPath from, SailPath to)
    {
        foreach (string name in to.Segments.Skip(from.Segments.Count))
        {
            from = from.Combine(name);
            MakeDirectory(session, from);
        }
    }
}
