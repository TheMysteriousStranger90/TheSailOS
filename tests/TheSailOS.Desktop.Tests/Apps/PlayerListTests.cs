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

    [Fact]
    public void Open_NoSoundCard_SaysSoAlsoWhenThePictureOfTheSoundComesLater()
    {
        _desktop.Test.Sound.IsAvailable = false;
        WriteSilence("/Home/anna/Documents/horn.wav");

        for (int i = 0; i < 30; i++)
        {
            _desktop.Desktop.OpenWith("player", SailPath.Parse("/Home/anna/Documents/horn.wav"));
            var player = (PlayerViewModel)_desktop.Desktop.Windows[^1].Content;
            LoggedInDesktop.WaitUntil(() => player.Levels.Count > 0 && player.Message is not null && _desktop.Test.Context.Runtime.Processes.Processes.Count == 0);
            LoggedInDesktop.WaitUntil(static () => true);

            Assert.Equal(_desktop.Test.Context.Texts.NoSoundCard, player.Message);
            _desktop.Desktop.Manager.Close(_desktop.Desktop.Windows[^1].Window);
        }
    }

    /// <summary>A second of a sound file with nothing to hear.</summary>
    private void WriteSilence(string path)
    {
        const int Rate = 8000;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + (2 * Rate));
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Rate);
            writer.Write(2 * Rate);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(2 * Rate);
            writer.Write(new byte[2 * Rate]);
        }

        _desktop.Test.Volume.System.Files.WriteAllBytes(_desktop.Desktop.Session.Identity, SailPath.Parse(path), stream.ToArray());
    }

    public void Dispose() => _desktop.Dispose();
}
