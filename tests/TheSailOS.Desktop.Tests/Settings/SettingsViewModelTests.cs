using System.Net;
using TheSailOS.Core.Network;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Settings;
using TheSailOS.Desktop.Settings.Rows;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests.Settings;

/// <summary>Without a screen; what it looks like is in the screen test.</summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly TestDesktop _test = new();
    private RootViewModel? _root;

    private RootViewModel Root => _root ?? throw new InvalidOperationException("Nobody is logged in.");

    private DesktopViewModel Desktop => Root.Desktop!;

    [Fact]
    public void Catalog_EverySection_OpensInEveryLanguage()
    {
        SettingsViewModel settings = Open("root", TemporarySystem.AdminPassword);

        foreach (InterfaceLanguage language in Enum.GetValues<InterfaceLanguage>())
        {
            Desktop.Change(Desktop.Preferences with { Language = language });
            foreach (SettingsSection section in settings.Sections)
            {
                settings.Show(section.Id);

                Assert.Same(section, settings.Selected);
                Assert.False(string.IsNullOrWhiteSpace(section.Title), section.Id);
                Assert.NotEmpty(section.Rows);
                Assert.All(section.Rows, row => Assert.False(string.IsNullOrWhiteSpace(row.Title), section.Id));
            }
        }

        Assert.Equal(settings.Sections.Count, settings.Sections.Select(section => section.Id).Distinct().Count());
        Assert.True(settings.Sections.Count >= 16);
    }

    [Theory]
    [InlineData("time zone", "clock")]
    [InlineData("часовой", "clock")]
    [InlineData("fuso", "clock")]
    [InlineData("vsim", "mouse")]
    [InlineData("contrast", "accessibility")]
    [InlineData("громкость", "sound")]
    [InlineData("dhcp", "network")]
    public void Query_AnyLanguageOrLayout_LeadsToTheLine(string query, string section)
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);

        settings.Query = query;
        settings.ShowFirstCommand.Execute(null);

        Assert.Equal(section, settings.Selected.Id);
        settings.Query = "";
        Assert.Empty(settings.Results);
    }

    [Fact]
    public void Query_Nonsense_FindsNothing()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);

        settings.Query = "xyzzy";
        settings.ShowFirstCommand.Execute(null);

        Assert.True(settings.IsNothingFound);
        Assert.Equal("display", settings.Selected.Id);
    }

    [Fact]
    public void SystemSetting_WithoutAnAdministrator_StaysAsItIs()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("security");
        StepperRow length = settings.Selected.Rows.OfType<StepperRow>().First();
        string before = length.ValueText;

        Assert.False(length.IsEnabled);
        length.GrowCommand.Execute(null);

        WaitUntil(() => length.ValueText == before);
        Assert.Equal(8, _test.Volume.System.Settings.MinimumPasswordLength);
    }

    [Fact]
    public void SystemSetting_AllowedByAnAdministrator_IsChangedAndLogged()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("security");
        Allow(settings, "root", TemporarySystem.AdminPassword);
        StepperRow length = settings.Selected.Rows.OfType<StepperRow>().First();

        length.GrowCommand.Execute(null);
        length.GrowCommand.Execute(null);

        WaitUntil(() => _test.Volume.System.Settings.MinimumPasswordLength == 12);
        Assert.Contains(_test.Volume.System.Log.ReadLast(5), line => line.Contains("root\tSetting password.min-length = 12", StringComparison.Ordinal));
    }

    [Fact]
    public void Grant_AfterALockOrSomeMinutesOrLostRights_IsOver()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        Allow(settings, "root", TemporarySystem.AdminPassword);
        _test.Volume.Clock.Advance(TimeSpan.FromMinutes(6));
        Assert.False(settings.IsUnlocked);

        Allow(settings, "root", TemporarySystem.AdminPassword);
        Root.LockNow();
        Assert.False(settings.IsUnlocked);

        Unlock();
        Allow(settings, "root", TemporarySystem.AdminPassword);
        _test.Volume.System.Users.Create("second", "a longer password", isAdministrator: true);
        _test.Volume.System.Users.SetDisabled("root", isDisabled: true);
        Assert.False(settings.IsUnlocked);
    }

    [Fact]
    public void Accounts_CreatedChangedAndDeleted_ByAnAdministrator()
    {
        SettingsViewModel settings = Open("root", TemporarySystem.AdminPassword);
        settings.Show("users");
        Allow(settings);

        Submit(settings, "new-user", "boris", "short");
        Assert.Equal("The password needs at least 8 characters.", Form(settings, "new-user").Message);
        Submit(settings, "new-user", "boris", "a fine password");
        Assert.True(Form(settings, "new-user").IsDone);
        Assert.True(_test.Volume.System.Users.Get("boris").MustChangePassword);

        Submit(settings, "join-user", "boris", "crew");
        Assert.True(_test.Volume.System.Users.Get("boris").Identity.IsInGroup("crew"));
        Press(settings, "administrator-boris");
        WaitUntil(() => _test.Volume.System.Users.Get("boris").Identity.IsAdministrator);
        Press(settings, "disable-boris");
        WaitUntil(() => _test.Volume.System.Users.Get("boris").IsDisabled);

        Press(settings, "delete-root");
        Assert.Equal("You cannot delete yourself.", settings.Message);
        Press(settings, "delete-boris");
        Root.Dialog!.AcceptCommand.Execute(null);
        WaitUntil(() => _test.Volume.System.Users.Find("boris") is null);
    }

    [Fact]
    public void OwnPassword_Changed_NeedsTheOldOne()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("users");

        Submit(settings, "old-password", "wrong", "a new password", "a new password");
        Assert.Equal("Wrong password.", Form(settings, "old-password").Message);
        Submit(settings, "old-password", TemporarySystem.AnnaPassword, "a new password", "another one");
        Assert.Equal("The passwords differ.", Form(settings, "old-password").Message);
        Submit(settings, "old-password", TemporarySystem.AnnaPassword, "a new password", "a new password");

        Assert.True(Form(settings, "old-password").IsDone);
        Assert.All(Form(settings, "old-password").Fields, field => Assert.Equal("", field.Text));
        Assert.Equal(LoginStatus.Success, _test.Volume.System.Authenticator.Login("anna", "a new password").Status);
    }

    [Fact]
    public void Network_FixedAddress_IsCheckedAndKept()
    {
        SettingsViewModel settings = Open("root", TemporarySystem.AdminPassword);
        settings.Show("network");
        Allow(settings);

        Submit(settings, "address", "10.0.0.5", "255.255.255.0", "10.0.0", "");
        Assert.False(Form(settings, "address").IsDone);
        Submit(settings, "address", "10.0.0.5", "255.255.255.0", "10.0.0.1", "");

        Assert.True(Form(settings, "address").IsDone);
        Assert.Equal(NetworkMode.Fixed, _test.Context.Runtime.Network.Settings.Mode);
        WaitUntil(() => IPAddress.Parse("10.0.0.5").Equals(_test.Network.GetStatus().Address));
        _test.Context.Runtime.Services.Stop("network");
    }

    [Fact]
    public void Tasks_OwnOnes_NeedNoAdministrator()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("tasks");

        Submit(settings, "task-time", "sometimes", "echo hi");
        Assert.False(Form(settings, "task-time").IsDone);
        Submit(settings, "task-time", "every 10m", "echo hi");

        ButtonRow row = Assert.Single(settings.Selected.Rows.OfType<ButtonRow>());
        Assert.Equal("echo hi", row.Title);
        Press(settings, "remove-1");
        WaitUntil(() => !settings.Selected.Rows.OfType<ButtonRow>().Any());
    }

    [Fact]
    public void Profiles_SavedUsedAndDeleted()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("profiles");
        Desktop.Change(Desktop.Preferences with { Accent = AccentColor.Teal, Scale = 125 });

        Submit(settings, "profile", "../x");
        Assert.False(Form(settings, "profile").IsDone);
        Submit(settings, "profile", "Evening");
        Desktop.Change(Desktop.Preferences with { Accent = AccentColor.Red, Scale = 100 });
        WaitUntil(() => HasButton(settings, "use-Evening"));
        Press(settings, "use-Evening");

        WaitUntil(() => Desktop.Preferences.Accent == AccentColor.Teal);
        Assert.Equal(125, _test.Used.Scale);
        Press(settings, "delete-Evening");
        WaitUntil(() => !HasButton(settings, "use-Evening"));
    }

    [Fact]
    public void Import_SettingsOfTheSystem_AskAnAdministrator()
    {
        SettingsViewModel settings = Open("anna", TemporarySystem.AnnaPassword);
        settings.Show("profiles");
        Desktop.Change(Desktop.Preferences with { Theme = DesktopTheme.Day });
        Submit(settings, "export", "~/Documents/my settings.txt");
        Assert.True(Form(settings, "export").IsDone);
        Desktop.Change(Desktop.Preferences with { Theme = DesktopTheme.Night });
        _test.Volume.System.Settings.Set("log.files", 9);

        FormRow import = Form(settings, "import");
        import.Fields[0].Text = "~/Documents/my settings.txt";
        import.SubmitCommand.Execute(null);
        WaitUntil(() => Root.Dialog is not null);
        Assert.Equal(DesktopTheme.Day, Desktop.Preferences.Theme);
        Assert.True(Root.Dialog!.NeedsAccount);
        Root.Dialog.Cancel();
        WaitUntil(() => !import.IsBusy);
        Assert.Equal("Only your own settings were imported.", import.Message);
        Assert.Equal(9, _test.Volume.System.Settings["log.files"]);

        import.SubmitCommand.Execute(null);
        WaitUntil(() => Root.Dialog is not null);
        Approve("root", TemporarySystem.AdminPassword);
        WaitUntil(() => _test.Volume.System.Settings["log.files"] == 4);
    }

    [Fact]
    public void StartApps_AfterTheLogin_AreOpen()
    {
        _test.Volume.WriteFile("/Home/anna/.desktop", "start=shortcuts nothing about\n");

        SignIn("anna", TemporarySystem.AnnaPassword);

        Assert.Equal(["shortcuts", "about"], Desktop.Windows.Select(window => window.App.Id));
    }

    [Fact]
    public void Clock_FormatsOfTheUser_AreUsed()
    {
        SignIn("anna", TemporarySystem.AnnaPassword);
        _test.Volume.System.Clock.Set(new DateTime(2027, 3, 4, 17, 6, 7));

        Desktop.Change(Desktop.Preferences with { Uses12Hours = true, ShowsSeconds = true, ShowsDate = false });
        Assert.Equal("5:06:07 PM", Desktop.Time);
        Assert.Equal("", Desktop.Date);

        Desktop.Change(Desktop.Preferences with { Uses12Hours = false, ShowsSeconds = false, ShowsDate = true });
        Assert.Equal("17:06", Desktop.Time);
        Assert.Equal("Thursday, 4 March", Desktop.Date);
    }

    public void Dispose() => _test.Dispose();

    private static void WaitUntil(Func<bool> condition) =>
        Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10)), "It did not happen in time.");

    private static FormRow Form(SettingsViewModel settings, string firstField) =>
        settings.Selected.Rows.OfType<FormRow>().Single(form => form.Fields[0].Id == firstField);

    private static void Submit(SettingsViewModel settings, string firstField, params string[] texts)
    {
        FormRow form = Form(settings, firstField);
        foreach ((int i, string text) in texts.Index())
        {
            form.Fields[i].Text = text;
        }

        form.SubmitCommand.Execute(null);
        WaitUntil(() => !form.IsBusy && form.Message is not null && !form.SubmitCommand.IsRunning);
    }

    private static bool HasButton(SettingsViewModel settings, string id) => Buttons(settings).Any(button => button.Id == id);

    private static void Press(SettingsViewModel settings, string id) => Buttons(settings).Single(button => button.Id == id).RunCommand.Execute(null);

    private static RowButton[] Buttons(SettingsViewModel settings) => [.. settings.Selected.Rows.ToArray().OfType<ButtonRow>().SelectMany(row => row.Buttons)];

    private SettingsViewModel Open(string name, string password)
    {
        SignIn(name, password);
        Desktop.ShowSettings("display");
        return Desktop.Windows.Select(window => window.Content).OfType<SettingsViewModel>().Single();
    }

    /// <summary>An administrator only confirms, others need the name and the password of one.</summary>
    private void Allow(SettingsViewModel settings, string? name = null, string password = "")
    {
        settings.ToggleLockCommand.Execute(null);
        if (name is null)
        {
            Root.Dialog!.AcceptCommand.Execute(null);
        }
        else
        {
            Approve(name, password);
        }

        WaitUntil(() => settings.IsUnlocked);
    }

    private void Approve(string name, string password)
    {
        Root.Dialog!.Name = name;
        Root.Dialog.Password = password;
        Root.Dialog.AcceptCommand.Execute(null);
    }

    private void Unlock()
    {
        Root.Lock!.Password = TemporarySystem.AnnaPassword;
        Root.Lock.UnlockCommand.Execute(null);
        WaitUntil(() => Root.Lock is null);
    }

    private void SignIn(string name, string password)
    {
        _root = new RootViewModel(_test.Context);
        Root.SignIn!.Name = name;
        Root.SignIn.Password = password;
        Root.SignIn.SubmitCommand.Execute(null);
        WaitUntil(() => Root.Desktop is not null);
    }
}
