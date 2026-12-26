using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests.Shell;

/// <summary>Without a screen; what it looks like is in the screen test.</summary>
public sealed class RootViewModelTests : IDisposable
{
    private readonly TestDesktop _test = new();

    [Fact]
    public void Refresh_NobodyTouchesAnything_LocksAfterTheTimeInTheSettings()
    {
        RootViewModel root = SignIn("anna", TemporarySystem.AnnaPassword);
        _test.Volume.Clock.Advance(TimeSpan.FromMinutes(9));
        root.Refresh();
        Assert.Null(root.Lock);

        root.NoteInput();
        _test.Volume.Clock.Advance(TimeSpan.FromMinutes(9));
        root.Refresh();
        Assert.Null(root.Lock);

        _test.Volume.Clock.Advance(TimeSpan.FromMinutes(2));
        root.Refresh();
        Assert.NotNull(root.Lock);
        Assert.False(root.IsDesktopVisible);
    }

    [Fact]
    public void Refresh_LockTimeZero_NeverLocks()
    {
        _test.Volume.System.Settings.Set("desktop.lock-minutes", 0);
        RootViewModel root = SignIn("anna", TemporarySystem.AnnaPassword);

        _test.Volume.Clock.Advance(TimeSpan.FromDays(3));
        root.Refresh();

        Assert.Null(root.Lock);
    }

    [Fact]
    public async Task Lock_WithAnOpenQuestion_AnswersItWithNo()
    {
        RootViewModel root = SignIn("root", TemporarySystem.AdminPassword);
        Task<string?> answer = root.ApproveAsync("Turn the network off");
        Assert.False(root.IsDesktopEnabled);

        root.LockNow();

        Assert.Null(await answer);
        Assert.Null(root.Dialog);
    }

    [Fact]
    public void SignOut_SessionOfAShell_LeavesTheShellAlone()
    {
        var session = new ShellSession(_test.Volume.System.Users, "anna");
        var root = new RootViewModel(_test.Context, session);
        bool isLeft = false;
        root.ExitRequested += (_, _) => isLeft = true;

        root.SignOut();

        Assert.True(isLeft);
        Assert.True(session.IsActive);
        Assert.Null(root.SignIn);
    }

    [Fact]
    public void SignOut_OwnSession_EndsItAndShowsTheLogin()
    {
        RootViewModel root = SignIn("anna", TemporarySystem.AnnaPassword);
        ShellSession session = root.Desktop!.Session;

        root.SignOut();

        Assert.False(session.IsActive);
        Assert.NotNull(root.SignIn);
        Assert.Empty(_test.Context.Runtime.Sessions.Entries);
    }

    [Fact]
    public async Task TurnOff_Restart_ReachesTheMachine()
    {
        RootViewModel root = SignIn("anna", TemporarySystem.AnnaPassword);

        await root.TurnOffAsync(isRestart: true);

        Assert.Equal("restart", _test.PowerCall);
    }

    [Fact]
    public void Refresh_FirstUserCreatedOnAnotherConsole_AsksForThePassword()
    {
        using var test = new TestDesktop(withUsers: false);
        var root = new RootViewModel(test.Context);
        Assert.Equal(SignInStage.FirstUser, root.SignIn!.Stage);
        root.SignIn.Repeated = "half of a pass";

        test.Volume.System.Users.CreateFirstAdministrator("root", TemporarySystem.AdminPassword);
        root.Refresh();

        Assert.Equal(SignInStage.Password, root.SignIn.Stage);
        Assert.False(root.SignIn.HasRepeated);
        Assert.Equal("", root.SignIn.Repeated);
    }

    public void Dispose() => _test.Dispose();

    private RootViewModel SignIn(string name, string password)
    {
        var root = new RootViewModel(_test.Context);
        root.SignIn!.Name = name;
        root.SignIn.Password = password;
        root.SignIn.SubmitCommand.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => root.Desktop is not null, TimeSpan.FromSeconds(10)), "The login did not finish.");
        return root;
    }
}
