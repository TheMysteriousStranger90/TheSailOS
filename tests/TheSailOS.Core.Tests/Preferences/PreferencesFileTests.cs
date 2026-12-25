using TheSailOS.Core.Preferences;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Preferences;

public sealed class PreferencesFileTests : IDisposable
{
    private readonly TemporarySystem _volume = new();
    private readonly PreferencesFile _file;
    private readonly ShellSession _anna;

    public PreferencesFileTests()
    {
        _file = new PreferencesFile(_volume.System.Files);
        _anna = new ShellSession(_volume.System.Users, "anna");
    }

    [Fact]
    public void Save_ThenLoad_ReturnsTheSame()
    {
        var preferences = new DesktopPreferences { Language = InterfaceLanguage.Italian, IsNight = false, Scale = 150, IsQuiet = true, Dock = ["about", "help"] };

        _file.Save(_anna, preferences);
        DesktopPreferences loaded = _file.Load(_anna, new DesktopPreferences());

        Assert.Equal(preferences with { Dock = null }, loaded with { Dock = null });
        Assert.Equal(preferences.Dock, loaded.Dock!);
    }

    [Fact]
    public void Load_WithoutAFile_GivesTheDefaults()
    {
        var defaults = new DesktopPreferences { Language = InterfaceLanguage.Russian };

        Assert.Same(defaults, _file.Load(_anna, defaults));
    }

    [Fact]
    public void Load_DamagedFile_IgnoresWhatMakesNoSense()
    {
        _volume.WriteFile("/Home/anna/.desktop", "language=klingon\nscale=9000\nscale\n=\nnight=maybe\nquiet=yes\r\nfuture=1\n");

        DesktopPreferences loaded = _file.Load(_anna, new DesktopPreferences());

        Assert.Equal(new DesktopPreferences { IsQuiet = true }, loaded);
    }

    public void Dispose() => _volume.Dispose();
}
