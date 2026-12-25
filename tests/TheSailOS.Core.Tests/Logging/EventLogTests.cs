using TheSailOS.Core.Logging;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Logging;

public sealed class EventLogTests : IDisposable
{
    private readonly TemporarySystem _volume = new(withUsers: false);

    private EventLog Log => _volume.System.Log;

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Write_MessageWithLineBreaks_StaysOneLine()
    {
        Log.Write(EventLevel.Warning, "anna", "first\n2026-12-25 12:00:00\tInfo\troot\tforged");

        string line = Assert.Single(Log.ReadLast(10));
        Assert.StartsWith("2026-12-25 12:00:00\tWarning\tanna\tfirst?", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_FullFile_RotatesAndKeepsTheConfiguredNumber()
    {
        _volume.System.Settings.Set("log.max-kilobytes", 16);
        _volume.System.Settings.Set("log.files", 2);

        for (int i = 0; i < 700; i++)
        {
            Log.Write(EventLevel.Info, "system", $"event {i} {new string('x', 80)}");
        }

        string directory = _volume.Directory + "/System/Logs";
        Assert.Equal(["system.1.log", "system.2.log", "system.log"], Directory.GetFiles(directory).Select(Path.GetFileName).Order());
        Assert.All(Directory.GetFiles(directory), file => Assert.InRange(new FileInfo(file).Length, 1, 16 * 1024));
        Assert.Contains("event 699", Log.ReadLast(1)[0], StringComparison.Ordinal);
    }
}
