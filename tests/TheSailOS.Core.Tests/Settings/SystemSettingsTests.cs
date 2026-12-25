using TheSailOS.Core.Settings;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Settings;

public sealed class SystemSettingsTests : IDisposable
{
    private readonly TemporarySystem _volume = new(withUsers: false);

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Set_ValidValue_SurvivesARestart()
    {
        _volume.System.Settings.Set("PASSWORD.min-length", 12);

        Assert.Equal(12, _volume.Reopen().Settings.MinimumPasswordLength);
    }

    [Theory]
    [InlineData("password.min-length", 1)]
    [InlineData("login.max-failures", 1000)]
    [InlineData("no.such-setting", 1)]
    public void Set_UnknownNameOrUnsafeValue_IsRefused(string name, int value)
    {
        Assert.Throws<ArgumentException>(() => _volume.System.Settings.Set(name, value));
    }

    [Fact]
    public void Load_UnsafeValueInTheFile_UsesTheDefault()
    {
        _volume.WriteFile("/System/settings.db", "TheSailOS settings 1\npassword.min-length\t0\nlog.files\t7\nend\n");

        SystemSettings settings = _volume.Reopen().Settings;

        Assert.Equal(8, settings.MinimumPasswordLength);
        Assert.Equal(7, settings.LogFiles);
    }
}
