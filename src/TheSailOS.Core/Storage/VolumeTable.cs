using System.Collections.Immutable;

namespace TheSailOS.Core.Storage;

/// <summary>
/// The open sticks and discs by their names in <c>/Media</c>. It may be read at any time; it is changed while
/// <see cref="DiskStore.SyncRoot"/> is held, so that nobody is just using a volume that goes away.
/// </summary>
public sealed class VolumeTable
{
    public static readonly SailPath Directory = SailPath.Parse("/Media");

    private ImmutableArray<MountedVolume> _volumes = [];

    public IReadOnlyList<MountedVolume> Volumes => _volumes;

    /// <summary>Whether a path belongs to a stick or a disc and not to the system volume.</summary>
    public static bool Contains(SailPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.IsWithin(Directory) && path.Value.Length > Directory.Value.Length;
    }

    /// <summary>The volume a path is on, or <see langword="null"/> for the system volume.</summary>
    public MountedVolume? Find(SailPath path)
    {
        if (Contains(path))
        {
            foreach (MountedVolume volume in _volumes)
            {
                if (path.IsWithin(volume.Path))
                {
                    return volume;
                }
            }
        }

        return null;
    }

    internal void Add(MountedVolume volume) => _volumes = _volumes.Add(volume);

    internal void Remove(MountedVolume volume) => _volumes = _volumes.Remove(volume);

    /// <summary>The account has another name now, or is gone and somebody else takes over its files.</summary>
    internal void ReplaceOwner(string owner, string newOwner) =>
        _volumes =
        [
            .. _volumes.Select(volume => volume.Ownership.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase)
                ? volume with { Ownership = volume.Ownership with { Owner = newOwner } }
                : volume),
        ];
}
