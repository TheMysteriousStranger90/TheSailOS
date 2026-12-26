using System.Globalization;
using System.Text;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Logging;

/// <summary>
/// The event log in <c>/System/Logs</c>. When the file is full it becomes <c>system.1.log</c>, the ones
/// before it move up by one, and the oldest is deleted.
/// </summary>
public sealed class EventLog(DiskStore store, SystemSettings settings, TimeProvider clock)
{
    private static readonly SailPath s_directory = SailPath.Parse("/System/Logs");
    private static readonly SailPath s_current = s_directory.Combine("system.log");

    /// <summary>Events that could not be written, for example because the disk is full. Logging never stops the system.</summary>
    public int LostEvents { get; private set; }

    /// <param name="level">How serious it is.</param>
    /// <param name="user">Who caused it, or <c>system</c>.</param>
    /// <param name="message">What happened. Never put a password or a command line here.</param>
    public void Write(EventLevel level, string user, string message)
    {
        string time = clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        byte[] line = Encoding.UTF8.GetBytes($"{time}\t{level}\t{OneLine(user)}\t{OneLine(message)}\n");

        try
        {
            lock (store.SyncRoot)
            {
                store.CreateDirectory(s_directory);
                if (store.FileExists(s_current)
                    && store.GetFileSize(s_current) + line.Length > settings.MaximumLogKilobytes * 1024L)
                {
                    Rotate();
                }

                store.Append(s_current, line);
            }
        }
        catch (IOException)
        {
            LostEvents++;
        }
    }

    /// <summary>The most recent lines of the current file, oldest first.</summary>
    public IReadOnlyList<string> ReadLast(int count)
    {
        if (!store.FileExists(s_current))
        {
            return [];
        }

        string[] lines = Encoding.UTF8.GetString(store.ReadAllBytes(s_current)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return [.. lines.TakeLast(count)];
    }

    /// <summary>Names typed by strangers end up here; a line break in one must not look like another event.</summary>
    private static string OneLine(string text) =>
        string.Concat(text.Select(character => char.IsControl(character) ? '?' : character));

    private static SailPath Archive(int number) =>
        s_directory.Combine(string.Create(CultureInfo.InvariantCulture, $"system.{number}.log"));

    private void Rotate()
    {
        for (int number = settings.LogFiles; store.FileExists(Archive(number)); number++)
        {
            store.DeleteFile(Archive(number));
        }

        for (int number = settings.LogFiles - 1; number >= 1; number--)
        {
            if (store.FileExists(Archive(number)))
            {
                store.Move(Archive(number), Archive(number + 1));
            }
        }

        store.Move(s_current, Archive(1));
    }
}
