using TheSailOS.Core.Preferences;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Preferences;

public sealed class PreferenceProfilesTests : IDisposable
{
    private readonly TemporarySystem _volume = new();
    private readonly PreferenceProfiles _profiles;
    private readonly ShellSession _anna;

    public PreferenceProfilesTests()
    {
        _profiles = new PreferenceProfiles(_volume.System.Files);
        _anna = new ShellSession(_volume.System.Users, "anna");
    }

    [Fact]
    public void Save_SeveralProfiles_ListsAndLoadsThem()
    {
        Assert.Empty(_profiles.List(_anna));

        _profiles.Save(_anna, "Work", new DesktopPreferences { Theme = DesktopTheme.Day });
        _profiles.Save(_anna, "evening 2", new DesktopPreferences { Accent = AccentColor.Teal });
        _profiles.Save(_anna, "Work", new DesktopPreferences { Theme = DesktopTheme.Contrast });

        Assert.Equal(["evening 2", "Work"], _profiles.List(_anna));
        Assert.Equal(DesktopTheme.Contrast, _profiles.Load(_anna, "Work", new DesktopPreferences()).Theme);
        Assert.Empty(_profiles.List(new ShellSession(_volume.System.Users, "root")));

        _profiles.Delete(_anna, "Work");
        Assert.Equal(["evening 2"], _profiles.List(_anna));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" work")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a name that is much too long")]
    public void Save_NameThatIsNoFileName_IsRefused(string name)
    {
        Assert.Throws<ArgumentException>(() => _profiles.Save(_anna, name, new DesktopPreferences()));
        Assert.False(PreferenceProfiles.IsValidName(name));
    }

    public void Dispose() => _volume.Dispose();
}
