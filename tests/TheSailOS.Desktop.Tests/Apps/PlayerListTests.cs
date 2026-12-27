using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Player;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class PlayerListTests : IDisposable
{
    private readonly LoggedInDesktop _desktop = new("anna", TemporarySystem.AnnaPassword);

    [Fact]
    public void Open_FileOfAnotherDirectory_KeepsItsListHoweverLateTheFirstOneComes()
    {
        _desktop.Test.Volume.WriteFile("/Home/anna/Documents/horn.wav", "no sound");
        _desktop.Test.Volume.WriteFile("/Home/anna/Documents/bell.wav", "no sound");

        for (int i = 0; i < 60; i++)
        {
            _desktop.Desktop.OpenWith("player", SailPath.Parse("/Home/anna/Documents/horn.wav"));
            var player = (PlayerViewModel)_desktop.Desktop.Windows[^1].Content;

            // Both lists have come when nothing works any more.
            LoggedInDesktop.WaitUntil(() => player.Message is not null && _desktop.Test.Context.Runtime.Processes.Processes.Count == 0);
            LoggedInDesktop.WaitUntil(static () => true);

            Assert.Equal(["bell", "horn"], player.Tracks.Select(track => track.Title).Order());
            _desktop.Desktop.Manager.Close(_desktop.Desktop.Windows[^1].Window);
        }
    }

    public void Dispose() => _desktop.Dispose();
}
