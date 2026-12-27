using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.History;

/// <summary>A disk that can be full and that can lose its power in the middle of a write.</summary>
internal sealed class FragileStore(string directory) : DiskStore(directory)
{
    private readonly string _directory = directory;

    /// <summary>How many changes still work before the power fails, or <see langword="null"/>.</summary>
    public int? ChangesUntilFailure { get; set; }

    /// <summary>How many bytes fit on the disk, or <see langword="null"/>.</summary>
    public long? Capacity { get; set; }

    internal override void BeforeChange(string file, ReadOnlySpan<byte> contents, bool isAppend = false)
    {
        if (ChangesUntilFailure is { } left)
        {
            if (left == 0)
            {
                if (contents.Length > 0)
                {
                    // Half of it is on the disk.
                    using var stream = new FileStream(file, isAppend ? FileMode.Append : FileMode.Create);
                    stream.Write(contents[..(contents.Length / 2)]);
                }

                throw new PowerFailureException();
            }

            ChangesUntilFailure = left - 1;
        }

        if (Capacity is { } capacity && contents.Length > 0)
        {
            long used = new DirectoryInfo(_directory).EnumerateFiles("*", SearchOption.AllDirectories).Where(other => other.FullName != Path.GetFullPath(file)).Sum(other => other.Length);
            if (used + contents.Length > capacity)
            {
                throw new IOException("The disk is full.");
            }
        }
    }
}
