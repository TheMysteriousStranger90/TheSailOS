using TheSailOS.Core.Input;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Input;

public sealed class KeyboardServiceTests : IDisposable
{
    private readonly ShellHarness _shell = new();

    [Fact]
    public void CheckKeys_HeldForAWhile_SwitchesOnce()
    {
        KeyboardService keyboard = _shell.Runtime.Keyboard;

        _shell.Keyboard.IsSwitchHeld = true;
        keyboard.CheckKeys();
        keyboard.CheckKeys();

        Assert.Same(KeyboardLayouts.Russian, keyboard.Current);
        Assert.Same(KeyboardLayouts.Russian, _shell.Keyboard.Layout);
    }

    [Fact]
    public void CheckKeys_PressedThreeTimes_ReturnsToTheFirstLayout()
    {
        var seen = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            _shell.Keyboard.IsSwitchHeld = true;
            _shell.Runtime.Keyboard.CheckKeys();
            _shell.Keyboard.IsSwitchHeld = false;
            _shell.Runtime.Keyboard.CheckKeys();
            seen.Add(_shell.Runtime.Keyboard.Current.Code);
        }

        Assert.Equal(["ru", "it", "en"], seen);
    }

    [Fact]
    public void Command_Layout_IsUsedNowButNotAfterARestart()
    {
        _shell.LogInAs("anna");

        Assert.Equal(ExitCode.Success, _shell.Execute("keyboard it"));

        Assert.Contains("* it  Italian", _shell.Output, StringComparison.Ordinal);
        Assert.Same(KeyboardLayouts.Italian, _shell.Keyboard.Layout);
        Assert.Same(KeyboardLayouts.English, _shell.Runtime.Keyboard.Default);
    }

    [Fact]
    public void Command_Default_NeedsAnAdministratorAndSurvivesARestart()
    {
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("keyboard -d ru"));
        Assert.Same(KeyboardLayouts.English, _shell.Keyboard.Layout);

        Assert.Equal(ExitCode.Success, _shell.LogInAs("root").Execute("keyboard -d ru"));

        var later = new KeyboardService(_shell.Keyboard, new TheSailOS.Core.Settings.SystemSettings(_shell.System.Store));
        Assert.Same(KeyboardLayouts.Russian, later.Current);
    }

    [Fact]
    public void Command_WrongArguments_ChangesNothing()
    {
        _shell.LogInAs("anna");

        Assert.Equal(ExitCode.Failure, _shell.Execute("keyboard de"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("keyboard en ru"));
        Assert.Same(KeyboardLayouts.English, _shell.Keyboard.Layout);
    }

    public void Dispose() => _shell.Dispose();
}
