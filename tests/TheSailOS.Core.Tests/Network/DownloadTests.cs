using System.Security.Cryptography;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Network;

public sealed class DownloadTests : IDisposable
{
    private static readonly byte[] s_file = CreateFile(1_500_000);

    private readonly WebServer _server = new();
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    private DownloadManager Downloads => _shell.Runtime.Downloads;

    private ShellSession Session => _shell.Session!;

    public void Dispose()
    {
        _shell.Dispose();
        _server.Dispose();
    }

    [Fact]
    public void Download_File_BelongsToTheUserAndIsOneStepOfTheHistory()
    {
        _server.Add("/boat.iso", s_file, "ETag: \"1\"");

        Assert.Equal(ExitCode.Success, _shell.Execute($"download {_server["/boat.iso"]}"));

        Assert.Equal("/Home/anna/boat.iso\n", _shell.Output);
        Assert.Equal(s_file, Read("/Home/anna/boat.iso"));
        Assert.Equal("anna", _shell.System.Files.GetEntry(Session.Identity, SailPath.Parse("/Home/anna/boat.iso")).Ownership.Owner);
        Assert.Empty(_shell.System.Store.GetNames(SailPath.Parse("/System/Downloads")));
        Assert.Equal(ExitCode.Success, _shell.Execute("downloads"));
        Assert.Contains("Done", _shell.Output, StringComparison.Ordinal);

        // The same name again does not replace the file.
        _shell.Execute($"download {_server["/boat.iso"]}");
        Assert.Contains("boat", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("/boat.iso", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Download_ConnectionBreaks_GoesOnWhereItStopped()
    {
        _server.Add("/boat.iso", s_file, "ETag: \"1\"");
        _server.BreakAfter("/boat.iso", 600_000, times: 2);

        Download done = Finish(Downloads.Add(Session, _server["/boat.iso"], Session.CurrentDirectory));

        Assert.Equal(DownloadState.Done, done.State);
        Assert.Equal(s_file, Read("/Home/anna/boat.iso"));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(s_file)), done.Checksum);
        Assert.Equal(3, _server.Requests.Count);
        Assert.Contains("Range: bytes=", _server.Requests.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void Resume_FileChangedMeanwhile_BeginsAgain()
    {
        _server.Add("/boat.iso", s_file, "ETag: \"1\"");
        _server.SlowDown("/boat.iso", TimeSpan.FromMilliseconds(15));
        Download download = Downloads.Add(Session, _server["/boat.iso"], Session.CurrentDirectory);
        Wait(() => _shell.System.Store.Exists(SailPath.Parse($"/System/Downloads/anna-{download.Id}")));
        Downloads.Pause(Session, download.Id);
        Assert.Equal(DownloadState.Paused, Downloads.Find(Session, download.Id)!.State);

        byte[] other = CreateFile(1_200_000);
        _server.Add("/boat.iso", other, "ETag: \"2\"");
        Downloads.Resume(Session, download.Id);

        Assert.Equal(DownloadState.Done, Finish(download).State);
        Assert.Equal(other, Read("/Home/anna/boat.iso"));
    }

    [Fact]
    public void Resume_AfterARestart_UsesWhatIsThere()
    {
        _server.Add("/boat.iso", s_file, "ETag: \"1\"");
        _server.SlowDown("/boat.iso", TimeSpan.FromMilliseconds(15));
        Download download = Downloads.Add(Session, _server["/boat.iso"], Session.CurrentDirectory);
        Wait(() => _shell.System.Store.Exists(SailPath.Parse($"/System/Downloads/anna-{download.Id}")));
        Downloads.Pause(Session, download.Id);
        Wait(() => _shell.Runtime.Processes.Processes.All(process => process.Name != "download"));
        _server.SlowDown("/boat.iso", TimeSpan.Zero);

        var later = new DownloadManager(_shell.System, _shell.Runtime.Space, _shell.Runtime.Processes, _shell.Runtime.Sessions);
        Download found = Assert.Single(later.GetAll(Session));
        Assert.Equal(DownloadState.Paused, found.State);
        Assert.InRange(found.Received, 1, s_file.Length - 1);
        later.Resume(Session, download.Id);
        Wait(() => later.Find(Session, download.Id)!.State == DownloadState.Done);

        Assert.Contains($"Range: bytes={found.Received}-", _server.Requests.Last(), StringComparison.Ordinal);
        Assert.Equal(s_file, Read("/Home/anna/boat.iso"));
    }

    [Fact]
    public void Download_WrongChecksum_LeavesNoFile()
    {
        _server.Add("/boat.iso", s_file);

        Assert.Equal(ExitCode.Failure, _shell.Execute($"download -c {new string('0', 64)} {_server["/boat.iso"]}"));
        Assert.Contains("checksum", _shell.Error, StringComparison.Ordinal);
        Assert.False(_shell.System.Store.Exists(SailPath.Parse("/Home/anna/boat.iso")));
        Assert.Equal(ExitCode.Success, _shell.Execute($"download -c {Convert.ToHexStringLower(SHA256.HashData(s_file))} {_server["/boat.iso"]}"));
    }

    [Fact]
    public void Remove_RunningDownload_DeletesItsPart()
    {
        _server.Add("/boat.iso", s_file, "ETag: \"1\"");
        _server.SlowDown("/boat.iso", TimeSpan.FromMilliseconds(15));
        Download download = Downloads.Add(Session, _server["/boat.iso"], Session.CurrentDirectory);
        SailPath part = SailPath.Parse($"/System/Downloads/anna-{download.Id}");
        Wait(() => _shell.System.Store.Exists(part));

        Downloads.Remove(Session, download.Id);

        Assert.Empty(Downloads.GetAll(Session));
        Wait(() => !_shell.System.Store.Exists(part) && _shell.Runtime.Processes.Processes.All(process => process.Name != "download"));
        Assert.False(_shell.System.Store.Exists(part));
    }

    [Fact]
    public void Download_ForeignDirectory_IsDenied()
    {
        Assert.Equal(ExitCode.Denied, _shell.Execute($"download -o /System {_server["/boat.iso"]}"));
        Assert.Empty(_server.Requests);
        Assert.Equal(ExitCode.Failure, _shell.Execute($"download {_server["/missing"]}"));
        Assert.Contains("404", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void List_NumberWithAPath_IsLeftOut()
    {
        _shell.System.Files.WriteAllBytes(
            Session.Identity,
            SailPath.Parse("/Home/anna/.downloads"),
            "../../users.db00\tPaused\thttps://a.org/\t/Home/anna/x\t\t\t\t\t\n0123456789ABCDEF\tRunning\thttps://a.org/\t/Home/anna/y\t10\t\t\t\t\n"u8);

        Download download = Assert.Single(Downloads.GetAll(Session));
        Assert.Equal("0123456789ABCDEF", download.Id);
        Assert.Equal(DownloadState.Paused, download.State);
    }

    [Fact]
    public void Download_ToTheScreen_GoesThroughAPipe()
    {
        _server.Add("/list", "one\ntwo\nthree\n");

        Assert.Equal(ExitCode.Success, _shell.Execute($"download -o - {_server["/list"]} | grep t"));
        Assert.Equal("two\nthree\n", _shell.Output);
    }

    private static byte[] CreateFile(int length)
    {
        byte[] file = new byte[length];
        new Random(length).NextBytes(file);
        return file;
    }

    private static void Wait(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(20)));

    private Download Finish(Download download)
    {
        Wait(() => Downloads.Find(Session, download.Id) is { IsActive: false });
        return Downloads.Find(Session, download.Id)!;
    }

    private byte[] Read(string path) => _shell.System.Files.ReadAllBytes(Session.Identity, SailPath.Parse(path));
}
