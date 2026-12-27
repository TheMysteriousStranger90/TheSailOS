using Org.BouncyCastle.Crypto.Digests;

namespace TheSailOS.Core.Storage;

/// <summary>
/// The only class that touches the disk. It maps <see cref="SailPath"/> to the mounted volume and lets one
/// caller in at a time, because the file systems of Cosmos have no locking. It does not check permissions:
/// users go through <see cref="FileService"/>.
/// </summary>
public class DiskStore(string rootDirectory)
{
    private const int CopyBufferSize = 64 * 1024;
    private const int LargestCluster = 32 * 1024;

    private static readonly SailPath s_journalPath = SailPath.Parse("/System/journal.tmp");

    /// <summary>Held during every operation. Take it around several operations that belong together.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>All that was written since the start, with some more for each file, because a disk gives room in clusters.</summary>
    internal long WrittenBytes { get; private set; }

    /// <summary>How often something was changed since the start.</summary>
    internal long Changes { get; private set; }

    /// <summary>The sticks and discs that are open now. They are in <c>/Media</c>.</summary>
    public VolumeTable Volumes { get; } = new();

    public virtual bool Exists(SailPath path) => FileExists(path) || DirectoryExists(path);

    public bool FileExists(SailPath path)
    {
        lock (SyncRoot)
        {
            return !IsBehindLink(path) && File.Exists(Map(path));
        }
    }

    public bool DirectoryExists(SailPath path)
    {
        lock (SyncRoot)
        {
            return !IsBehindLink(path) && Directory.Exists(Map(path));
        }
    }

    public long GetFileSize(SailPath path)
    {
        lock (SyncRoot)
        {
            return new FileInfo(Map(path)).Length;
        }
    }

    /// <summary>The names in a directory exactly as the disk stores them.</summary>
    public IReadOnlyList<string> GetNames(SailPath directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        lock (SyncRoot)
        {
            if (directory == VolumeTable.Directory)
            {
                return [.. Volumes.Volumes.Select(static volume => volume.Path.Name)];
            }

            IEnumerable<string> names = Directory.EnumerateFileSystemEntries(Map(directory)).Select(static entry => Path.GetFileName(entry));

            // Other systems allow names on their sticks that nobody could type here.
            // And links are not followed, so they are not shown either.
            return Volumes.Find(directory) is { } volume
                ? [.. names.Where(name => SailPath.IsValidName(name) && !volume.Mount.IsLink(Map(directory), name))]
                : [.. names];
        }
    }

    /// <summary>
    /// Finishes a write that a power failure interrupted. Has to run before anything else is written to the
    /// volume: until then no other file can have taken the space the interrupted one was using.
    /// </summary>
    public void Recover()
    {
        lock (SyncRoot)
        {
            if (!FileExists(s_journalPath))
            {
                return;
            }

            if (JournalEntry.TryParse(File.ReadAllBytes(Map(s_journalPath))) is { } entry && DirectoryExists(entry.Path.Parent))
            {
                WriteInPlace(Map(entry.Path), entry.Contents);
            }

            File.Delete(Map(s_journalPath));
        }
    }

    public byte[] ReadAllBytes(SailPath path)
    {
        lock (SyncRoot)
        {
            return File.ReadAllBytes(Map(path));
        }
    }

    /// <summary>
    /// Replaces a file as a whole. The new contents go to a journal first, so after a power failure
    /// <see cref="Recover"/> leaves either the old or the new contents, never a mixture. Writing a second file
    /// and renaming it is not safe here: FAT adds the new name before it removes the old one, and in between
    /// two files own the same space.
    /// </summary>
    public void WriteAllBytes(SailPath path, ReadOnlySpan<byte> contents)
    {
        lock (SyncRoot)
        {
            string target = Map(path);
            if (VolumeTable.Contains(path))
            {
                // The journal would be on another disk, and the stick may be somewhere else after the next start.
                WriteOrKeep(target, contents);
                return;
            }

            string journal = Map(s_journalPath);
            try
            {
                WriteInPlace(journal, new JournalEntry(path, contents.ToArray()).ToBytes());
            }
            catch (IOException)
            {
                // The disk is full. The file itself was not touched.
                File.Delete(journal);
                throw;
            }

            byte[]? previous = File.Exists(target) ? File.ReadAllBytes(target) : null;
            try
            {
                WriteInPlace(target, contents);
            }
            catch (IOException) when (previous is not null)
            {
                // There was room for the journal only. The old contents fit into the space they had.
                WriteInPlace(target, previous);
                File.Delete(journal);
                throw;
            }

            File.Delete(journal);
        }
    }

    /// <summary>Whether something can be renamed from one path to the other, or has to be copied.</summary>
    public bool AreOnOneVolume(SailPath first, SailPath second) => Volumes.Find(first) == Volumes.Find(second);

    /// <summary>Writes a file without the journal. Only for files that nothing refers to before they are complete.</summary>
    public void WriteDirectly(SailPath path, ReadOnlySpan<byte> contents)
    {
        lock (SyncRoot)
        {
            WriteInPlace(Map(path), contents);
        }
    }

    public void Append(SailPath path, ReadOnlySpan<byte> contents)
    {
        lock (SyncRoot)
        {
            BeforeChange(Map(path), contents, isAppend: true);
            Count(contents.Length);
            using var stream = new FileStream(Map(path), FileMode.Append, FileAccess.Write);
            stream.Write(contents);
            stream.Flush(flushToDisk: true);
        }
    }

    /// <summary>The SHA-256 of a file of any size. The disk is free for others between two pieces.</summary>
    /// <returns><see langword="null"/> if it was cancelled.</returns>
    internal string? ComputeSha256(SailPath path, Func<bool> isCancelled)
    {
        var digest = new Sha256Digest();
        bool isWanted = true;
        ReadInPieces(path, 0, piece =>
        {
            isWanted = isWanted && !isCancelled();
            if (isWanted)
            {
                digest.BlockUpdate(piece);
            }

            return isWanted;
        });
        if (!isWanted)
        {
            return null;
        }

        byte[] hash = new byte[digest.GetDigestSize()];
        digest.DoFinal(hash, 0);
        return Convert.ToHexString(hash);
    }

    /// <summary>Reads a file of any size. The disk is free for others between two pieces.</summary>
    internal void ReadInPieces(SailPath path, long start, Action<ReadOnlySpan<byte>> read) => ReadInPieces(path, start, piece =>
    {
        read(piece);
        return true;
    });

    private void ReadInPieces(SailPath path, long position, Func<ReadOnlySpan<byte>, bool> read)
    {
        byte[] buffer = new byte[PieceBuffers.Size];
        while (true)
        {
            int count;
            lock (SyncRoot)
            {
                using var stream = new FileStream(Map(path), FileMode.Open, FileAccess.Read);
                stream.Position = Math.Min(position, stream.Length);
                count = stream.Read(buffer, 0, buffer.Length);
            }

            if (count == 0 || !read(buffer.AsSpan(0, count)))
            {
                return;
            }

            position += count;
        }
    }

    /// <summary>Reads a part of a file.</summary>
    /// <returns>How many bytes there were; less than asked for only at the end.</returns>
    internal int ReadAt(SailPath path, long offset, Span<byte> target)
    {
        lock (SyncRoot)
        {
            using var stream = new FileStream(Map(path), FileMode.Open, FileAccess.Read);
            if (offset >= stream.Length)
            {
                return 0;
            }

            stream.Position = offset;
            return stream.ReadAtLeast(target, target.Length, throwOnEndOfStream: false);
        }
    }

    public void CopyFile(SailPath source, SailPath destination)
    {
        lock (SyncRoot)
        {
            using var from = new FileStream(Map(source), FileMode.Open, FileAccess.Read);
            using var to = new FileStream(Map(destination), FileMode.CreateNew, FileAccess.Write);
            Count(from.Length);
            from.CopyTo(to, CopyBufferSize);
        }
    }

    public void CreateDirectory(SailPath path)
    {
        lock (SyncRoot)
        {
            Count(0);
            Directory.CreateDirectory(Map(path));
        }
    }

    public void Move(SailPath source, SailPath destination)
    {
        lock (SyncRoot)
        {
            BeforeChange(Map(source), []);
            if (DirectoryExists(source))
            {
                Directory.Move(Map(source), Map(destination));
            }
            else
            {
                File.Move(Map(source), Map(destination));
            }
        }
    }

    public void DeleteFile(SailPath path)
    {
        lock (SyncRoot)
        {
            BeforeChange(Map(path), []);
            Changes++;
            File.Delete(Map(path));
        }
    }

    /// <summary>Deletes a directory with everything in it.</summary>
    public void DeleteDirectory(SailPath path)
    {
        lock (SyncRoot)
        {
            BeforeChange(Map(path), []);
            Changes++;
            Directory.Delete(Map(path), recursive: true);
        }
    }

    /// <summary>Called right before the disk changes, so that tests can let it be full or cut the power.</summary>
    internal virtual void BeforeChange(string file, ReadOnlySpan<byte> contents, bool isAppend = false)
    {
    }

    private void Count(long length)
    {
        WrittenBytes += length + LargestCluster;
        Changes++;
    }

    /// <summary>Without a journal: if there is no room, the old contents stay.</summary>
    private void WriteOrKeep(string file, ReadOnlySpan<byte> contents)
    {
        byte[]? previous = File.Exists(file) ? File.ReadAllBytes(file) : null;
        try
        {
            WriteInPlace(file, contents);
        }
        catch (IOException) when (previous is not null && File.Exists(file))
        {
            WriteInPlace(file, previous);
            throw;
        }
    }

    private void WriteInPlace(string file, ReadOnlySpan<byte> contents)
    {
        BeforeChange(file, contents);
        Count(contents.Length);
        using var stream = new FileStream(file, FileMode.Create, FileAccess.Write);
        stream.Write(contents);
        stream.Flush(flushToDisk: true);
    }

    /// <summary>
    /// The only way from a path of a user to one of the kernel. The rights were checked for the path as it is written, so
    /// nothing on it may lead somewhere else.
    /// </summary>
    private string Map(SailPath path)
    {
        if (path.IsRoot)
        {
            return rootDirectory;
        }

        if (Volumes.Find(path) is not { } volume)
        {
            return rootDirectory + path.Value;
        }

        return IsBehindLink(path)
            ? throw new UnauthorizedAccessException($"{path} is a link. Links on sticks and discs are not followed.")
            : volume.RootDirectory + path.Value[volume.Path.Value.Length..];
    }

    /// <summary>Whether a path, or a directory on the way to it, is a symbolic link. FAT has none, so only volumes are asked.</summary>
    private bool IsBehindLink(SailPath path)
    {
        if (Volumes.Find(path) is not { } volume)
        {
            return false;
        }

        string directory = volume.RootDirectory;
        foreach (string name in path.Segments.Skip(volume.Path.Segments.Count))
        {
            if (volume.Mount.IsLink(directory, name))
            {
                return true;
            }

            directory = $"{directory}/{name}";
        }

        return false;
    }
}
