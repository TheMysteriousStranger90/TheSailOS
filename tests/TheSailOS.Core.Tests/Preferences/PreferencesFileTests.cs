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
        var preferences = new DesktopPreferences
        {
            Language = InterfaceLanguage.Italian,
            Theme = DesktopTheme.Contrast,
            Accent = AccentColor.Orange,
            Scale = 150,
            Wallpaper = WallpaperScene.Picture,
            WallpaperFile = "~/Documents/sea = sky.png",
            MouseSpeed = 175,
            IsLeftHanded = true,
            IsScrollReversed = true,
            PointerSize = 200,
            IsQuiet = true,
            HasNotificationSound = true,
            NotificationSeconds = 10,
            Uses12Hours = true,
            ShowsSeconds = true,
            ShowsDate = false,
            Dock = ["about", "help"],
            StartApps = ["help"],
        };

        _file.Save(_anna, preferences);
        DesktopPreferences loaded = _file.Load(_anna, new DesktopPreferences());

        Assert.Equivalent(preferences, loaded, strict: true);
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
        _volume.WriteFile("/Home/anna/.desktop", "language=klingon\nscale=9000\nscale\n=\ntheme=2\naccent=\nmouse-speed=5\nquiet=yes\r\nfuture=1\n");

        DesktopPreferences loaded = _file.Load(_anna, new DesktopPreferences());

        Assert.Equal(new DesktopPreferences { IsQuiet = true }, loaded);
    }

    [Theory]
    [InlineData("night=no", DesktopTheme.Day)]
    [InlineData("night=yes", DesktopTheme.Night)]
    [InlineData("night=maybe", DesktopTheme.Night)]
    public void Load_FileWithoutThemes_KnowsNightAndDay(string text, DesktopTheme expected)
    {
        _volume.WriteFile("/Home/anna/.desktop", text);

        Assert.Equal(expected, _file.Load(_anna, new DesktopPreferences()).Theme);
    }

    public void Dispose() => _volume.Dispose();
}
