using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace TheSailOS.Core.Storage.Boot;

/// <summary>
/// Copies what a computer needs to start from the disc of TheSailOS to a volume of a disk. Each file is read again and
/// compared, because a mistake would only be noticed at the next start.
/// </summary>
public static class BootFiles
{
    private const string FirstKernel = "TheSailOS.Kernel.elf";
    private const string SecondKernel = "TheSailOS.Kernel.2.elf";
    private const string LoaderDirectory = "/EFI/BOOT";
    private const string KernelDirectory = "/boot";
    private const string MenuDirectory = KernelDirectory + "/limine";
    private const string MenuFile = MenuDirectory + "/limine.conf";
    private const string BiosLoader = MenuDirectory + "/limine-bios.sys";

    /// <summary>Whether a directory is that of a disc or a volume that TheSailOS can start from.</summary>
    public static bool AreIn(string root) => File.Exists(root + MenuFile) && File.Exists($"{root}{KernelDirectory}/{FirstKernel}");

    /// <summary>Whether the kernel on a disc is for a processor. There are discs for two kinds.</summary>
    public static bool IsFor(string root, Architecture architecture)
    {
        const int MachinePosition = 18;

        Span<byte> head = stackalloc byte[MachinePosition + sizeof(ushort)];
        using FileStream file = File.OpenRead($"{root}{KernelDirectory}/{FirstKernel}");
        return file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length
            && head.StartsWith("\u007fELF"u8)
            && BinaryPrimitives.ReadUInt16LittleEndian(head[MachinePosition..]) == architecture switch
            {
                Architecture.X64 => 62,
                Architecture.Arm64 => 183,
                _ => -1,
            };
    }

    /// <summary>Whether a volume is one that <see cref="Install"/> has made.</summary>
    public static bool AreInstalled(string root) => ReadMenu(root) is not null;

    /// <summary>The bytes that <see cref="Install"/> writes.</summary>
    public static long GetSize(string source) => FindFiles(source).Sum(static file => new FileInfo(file.Source).Length);

    /// <summary>Copies everything to an empty volume.</summary>
    /// <param name="source">The root directory of the disc.</param>
    /// <param name="target">The root directory of the volume.</param>
    /// <param name="gate">Held while the disk is used, but not all the time.</param>
    /// <param name="report">Told how much is done, in percent.</param>
    /// <exception cref="IOException">Something cannot be read or written, or was written wrong.</exception>
    public static void Install(string source, string target, object gate, Action<int> report)
    {
        ArgumentNullException.ThrowIfNull(gate);
        (string Source, string Target)[] files = FindFiles(source);
        var progress = new Progress(files.Sum(static file => new FileInfo(file.Source).Length), report);
        lock (gate)
        {
            Directory.CreateDirectory(target + LoaderDirectory);
            Directory.CreateDirectory(target + MenuDirectory);
        }

        foreach ((string from, string to) in files)
        {
            Copy(from, target + to, gate, progress);
        }

        lock (gate)
        {
            WriteMenu(target, new BootMenu(FirstKernel));
        }
    }

    /// <summary>Puts the system of a disc beside the one that is installed, and starts it from now on. The old one stays in the menu.</summary>
    /// <returns>False if it is the same one.</returns>
    /// <exception cref="IOException">Something cannot be read or written, or was written wrong. The old system starts as before.</exception>
    public static bool Update(string source, string target, object gate, Action<int> report)
    {
        ArgumentNullException.ThrowIfNull(gate);
        string from = $"{source}{KernelDirectory}/{FirstKernel}";
        BootMenu menu;
        lock (gate)
        {
            menu = ReadMenu(target) ?? throw new IOException("The menu of the boot loader is damaged.");
        }

        string current = $"{target}{KernelDirectory}/{menu.Kernel}";
        long length = new FileInfo(from).Length;
        if (length == new FileInfo(current).Length && GetChecksum(from, gate, null) == GetChecksum(current, gate, null))
        {
            return false;
        }

        string next = menu.Kernel == FirstKernel ? SecondKernel : FirstKernel;
        string place = $"{target}{KernelDirectory}/{next}";
        lock (gate)
        {
            // The one before the last makes room. Until the new one is complete, the menu must not offer it.
            WriteMenu(target, menu with { Previous = null });
            File.Delete(place);
        }

        Copy(from, place, gate, new Progress(length, report));
        lock (gate)
        {
            WriteMenu(target, menu with { Kernel = next, Previous = menu.Kernel });
        }

        return true;
    }

    /// <returns><see langword="null"/> if there is none, or it is not from this system.</returns>
    public static BootMenu? ReadMenu(string root) =>
        File.Exists(root + MenuFile) ? BootMenu.Parse(File.ReadAllText(root + MenuFile, Encoding.ASCII)) : null;

    /// <summary>Writes the menu over the old one. The file does not change its size, so the file system changes nothing but the contents.</summary>
    public static void WriteMenu(string root, BootMenu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        using var file = new FileStream(root + MenuFile, FileMode.OpenOrCreate, FileAccess.Write);
        file.Write(menu.ToBytes());
        file.Flush(flushToDisk: true);
    }

    private static (string Source, string Target)[] FindFiles(string source) =>
    [
        .. Directory.GetFiles(source + LoaderDirectory).Select(file => (file, $"{LoaderDirectory}/{Path.GetFileName(file)}")),
        (source + BiosLoader, BiosLoader),
        ($"{source}{KernelDirectory}/{FirstKernel}", $"{KernelDirectory}/{FirstKernel}"),
    ];

    private static void Copy(string source, string target, object gate, Progress progress)
    {
        uint expected = 0;
        byte[] buffer = PieceBuffers.Take();
        try
        {
            using FileStream input = Open(source, gate);
            using FileStream output = OpenNew(target, gate);
            while (true)
            {
                int length;
                lock (gate)
                {
                    length = input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                    output.Write(buffer, 0, length);
                }

                if (length == 0)
                {
                    break;
                }

                expected = AddTo(expected, buffer.AsSpan(0, length));
                progress.Add(length);
            }

            lock (gate)
            {
                output.Flush(flushToDisk: true);
            }
        }
        finally
        {
            PieceBuffers.GiveBack(buffer);
        }

        if (GetChecksum(target, gate, progress) != expected)
        {
            throw new IOException($"{Path.GetFileName(target)} was written wrong. The disk may be damaged.");
        }
    }

    private static uint GetChecksum(string path, object gate, Progress? progress)
    {
        uint checksum = 0;
        byte[] buffer = PieceBuffers.Take();
        try
        {
            using FileStream input = Open(path, gate);
            while (true)
            {
                int length;
                lock (gate)
                {
                    length = input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                }

                if (length == 0)
                {
                    return checksum;
                }

                checksum = AddTo(checksum, buffer.AsSpan(0, length));
                progress?.Add(length);
            }
        }
        finally
        {
            PieceBuffers.GiveBack(buffer);
        }
    }

    private static FileStream Open(string path, object gate)
    {
        lock (gate)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);
        }
    }

    private static FileStream OpenNew(string path, object gate)
    {
        lock (gate)
        {
            return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 0);
        }
    }

    /// <summary>CRC-32C. It finds mistakes of a disk; nobody has to be kept from making some on purpose.</summary>
    private static uint AddTo(uint checksum, ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<ulong> words = MemoryMarshal.Cast<byte, ulong>(bytes);
        foreach (ulong word in words)
        {
            checksum = BitOperations.Crc32C(checksum, word);
        }

        foreach (byte last in bytes[(words.Length * sizeof(ulong))..])
        {
            checksum = BitOperations.Crc32C(checksum, last);
        }

        return checksum;
    }

    /// <summary>Each byte is written once and read once.</summary>
    private sealed class Progress(long size, Action<int> report)
    {
        private long _done;
        private int _percent = -1;

        public void Add(int bytes)
        {
            _done += bytes;
            int percent = size == 0 ? 100 : (int)(_done * 50 / size);
            if (percent != _percent)
            {
                _percent = percent;
                report(percent);
            }
        }
    }
}
