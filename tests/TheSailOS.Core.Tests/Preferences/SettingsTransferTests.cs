using TheSailOS.Core.Preferences;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Preferences;

public sealed class SettingsTransferTests : IDisposable
{
    private readonly TemporarySystem _here = new();
    private readonly TemporarySystem _there = new();

    [Fact]
    public void Import_WhatAnotherMachineExported_GivesItsSettings()
    {
        _here.System.Settings.Set("password.min-length", 12);
        _here.System.Settings.Set("time.zone-minutes", -300);
        _here.System.Settings.Set("time.correction-seconds", 77);
        var preferences = new DesktopPreferences { Theme = DesktopTheme.Day, Language = InterfaceLanguage.Italian, StartApps = ["about"] };

        string text = SettingsTransfer.Export(preferences, _here.System.Settings);
        (DesktopPreferences imported, IReadOnlyDictionary<string, int> changes) =
            SettingsTransfer.Import(text, new DesktopPreferences(), _there.System.Settings);

        Assert.Equal(PreferencesText.Format(preferences), PreferencesText.Format(imported));
        Assert.Equal(["password.min-length", "time.zone-automatic", "time.zone-minutes"], changes.Keys.Order());
        Assert.Equal(12, changes["password.min-length"]);
        Assert.Equal(-300, changes["time.zone-minutes"]);
    }

    [Fact]
    public void Export_HasNoAccounts()
    {
        string text = SettingsTransfer.Export(new DesktopPreferences(), _here.System.Settings);

        Assert.DoesNotContain("anna", text, StringComparison.Ordinal);
        Assert.DoesNotContain("argon", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Import_ValuesOutOfRangeAndStrangeLines_AreLeftOut()
    {
        const string Text = "# TheSailOS settings 1\ntheme=day\nscale=7\nsystem.password.min-length=0\nsystem.nothing=1\nsystem.log.files=many\n";

        (DesktopPreferences imported, IReadOnlyDictionary<string, int> changes) =
            SettingsTransfer.Import(Text, new DesktopPreferences { Scale = 150 }, _there.System.Settings);

        Assert.Equal(DesktopTheme.Day, imported.Theme);
        Assert.Equal(150, imported.Scale);
        Assert.Empty(changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("theme=day")]
    public void Import_AnotherFile_IsRefused(string text) =>
        Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(text, new DesktopPreferences(), _there.System.Settings));

    [Fact]
    public void Changed_IsRaisedAfterTheValueIsThere()
    {
        SystemSettings settings = _here.System.Settings;
        var seen = new List<(string, int)>();
        settings.Changed += name => seen.Add((name, settings[name]));

        settings.Set("SOUND.volume", 30);
        Assert.Throws<ArgumentException>(() => settings.Set("sound.volume", 101));

        Assert.Equal([("sound.volume", 30)], seen);
    }

    public void Dispose()
    {
        _here.Dispose();
        _there.Dispose();
    }
}
