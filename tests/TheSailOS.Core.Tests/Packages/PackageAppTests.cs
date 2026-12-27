using System.Collections.Concurrent;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Packages.Ui;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Packages;

public sealed class PackageAppTests : IDisposable, IAppHost
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");
    private readonly ConcurrentQueue<string> _reports = new();
    private PackageApp? _app;
    private volatile AppElement? _root;
    private volatile string? _end;

    public PackageAppTests() => _shell.Runtime.Sessions.Add(Session, console: 1);

    bool IAppHost.IsDark => true;

    private ShellSession Session => _shell.Session!;

    public void Dispose()
    {
        _app?.Dispose();
        _shell.Dispose();
    }

    [Fact]
    public void App_ShowsItsWindow_AndAnswers()
    {
        Start("""
            local n = 0
            local label = ui.text { text = 'Clicked 0', size = 20, bold = true, color = 'accent' }
            local name = ui.input { hint = 'Name', value = 'Bob' }
            name.change = function(text) label.text = 'Hello ' .. text .. name.value end
            local pick = ui.choice { options = { 'a', 'b' }, index = 2, change = function(i) label.text = 'picked ' .. i end }
            ui.title('Counter')
            ui.show(ui.column { padding = 10, label, ui.button { text = '+', click = function() n = n + 1 label.text = 'Clicked ' .. n end }, name, pick, ui.check { text = 'x', change = function(on) label.text = tostring(on) end } })
            """);

        AppElement label = Find(AppElementKind.Text);
        Assert.Equal(("Clicked 0", 20, true, "accent"), (label.Text, label.Size, label.IsBold, label.Color));
        Assert.Equal((AppElementKind.Column, 10), (_root!.Kind, _root.Padding));
        Assert.Equal((1, "Bob"), (Find(AppElementKind.Choice).Index, Find(AppElementKind.Input).Value));

        Post("click", AppElementKind.Button);
        Post("click", AppElementKind.Button);
        Assert.Equal("Clicked 2", Find(AppElementKind.Text).Text);
        Post("change", AppElementKind.Input, "Eve");
        Assert.Equal("Hello EveEve", Find(AppElementKind.Text).Text);
        Post("change", AppElementKind.Choice, 0);
        Assert.Equal("picked 1", Find(AppElementKind.Text).Text);
        Post("change", AppElementKind.Check, true);
        Assert.Equal("true", Find(AppElementKind.Text).Text);
        Assert.Equal(0, Find(AppElementKind.Check).Stamp);
    }

    [Fact]
    public void App_Template_KeepsItsList()
    {
        Assert.Equal(0, _shell.Execute("package new -t app things && package install -y things"));
        Run("things");
        AppElement input = Find(AppElementKind.Input);
        _app!.Post("change", input.Id, "Buy a sail");
        _app.Post("enter", input.Id);
        Wait();

        Assert.Equal("", Find(AppElementKind.Input).Value);
        Assert.Equal("Buy a sail", Find(AppElementKind.Check).Text);
        Post("change", AppElementKind.Check, true);
        Assert.Contains(Session.Messages, static message => message.Contains("Done: Buy a sail", StringComparison.Ordinal));
        Assert.Equal("", string.Join("; ", _reports));

        _app.Dispose();
        Run("things");
        Assert.True(Find(AppElementKind.Check).IsChecked);
        Assert.Contains(All(_root!), static element => element.Text == "0 of 1 left");
    }

    [Fact]
    public void Game_Template_DrawsAndPlays()
    {
        Assert.Equal(0, _shell.Execute("package new -t game bricks && package install -y bricks"));
        Run("bricks");
        _app!.Post("size", Find(AppElementKind.Canvas).Id, 500.0, 400.0);
        WaitUntil(() => Find(AppElementKind.Canvas).Shapes.Any(static shape => shape.Text.StartsWith("Press space", StringComparison.Ordinal)));

        _app.Post("key", Find(AppElementKind.Canvas).Id, "Space", true);
        WaitUntil(() => Find(AppElementKind.Canvas).Shapes.Count(static shape => shape.Kind == AppShapeKind.Rectangle) == 33);
        double before = Find(AppElementKind.Canvas).Shapes.First(static shape => shape.Color == "accent").X;
        _app.Post("move", Find(AppElementKind.Canvas).Id, 400.0, 10.0);
        WaitUntil(() => Find(AppElementKind.Canvas).Shapes.First(static shape => shape.Color == "accent").X > before + 50);
        Assert.Equal("", string.Join("; ", _reports));
    }

    [Fact]
    public void App_Mistake_IsReportedAndItGoesOn()
    {
        Start("local t = ui.text('a') ui.show(ui.column { t, ui.button { text = 'x', click = function() t.text = 'b' local x = nil x.y = 1 end } }) print('hello')");
        Assert.Contains("hello", _reports);

        Post("click", AppElementKind.Button);

        Assert.Equal("b", Find(AppElementKind.Text).Text);
        Assert.Contains(_reports, static report => report.Contains("main.lua:1: attempt to index a nil value", StringComparison.Ordinal));
        Assert.Null(_end);
    }

    [Theory]
    [InlineData("ui.close() ui.show(ui.text('x'))", "")]
    [InlineData("error('broken')", "broken")]
    [InlineData("print('no window')", "")]
    [InlineData("local r = ui.column {} r:add(r) ui.show(r)", "a part cannot be in itself")]
    [InlineData("while true do ui.text('x') end", "too many parts")]
    [InlineData("ui.show(ui.text { colour = 'red' })", "has no 'colour'")]
    public void App_Ends_AndSaysWhy(string code, string expected)
    {
        Install(code);
        Run("tool");

        WaitUntil(() => _end is not null);
        Assert.Contains(expected, _end, StringComparison.Ordinal);
    }

    [Fact]
    public void App_FunctionThatNeverEnds_IsStopped()
    {
        Start("ui.show(ui.button { text = 'x', click = function() while true do pcall(function() while true do end end) end end })");
        _app!.Post("click", _root!.Id);

        WaitUntil(() => _end is not null);

        Assert.Equal("The script takes too long.", _end);
    }

    void IAppHost.Show(AppElement root) => _root = root;

    void IAppHost.SetTitle(string title) => Assert.Equal("Counter", title);

    void IAppHost.Focus(int id)
    {
    }

    string? IAppHost.Ask(PageQuestion question, CancellationToken cancellation) => "";

    void IAppHost.Report(string message) => _reports.Enqueue(message);

    void IAppHost.Close(string? message) => _end = message ?? "";

    private static IEnumerable<AppElement> All(AppElement element) => element.Children.SelectMany(All).Prepend(element);

    private static void WaitUntil(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(30)));

    private void Start(string main)
    {
        Install(main);
        Run("tool");
    }

    private void Install(string main)
    {
        _shell.Volume.WriteFile("/Home/anna/tool/package.txt", "name = tool\ntype = app");
        _shell.Volume.WriteFile("/Home/anna/tool/main.lua", main);
        _shell.Runtime.Packages.Install(Session, _shell.Runtime.Packages.Read(Session, SailPath.Parse("/Home/anna/tool")), []);
    }

    private void Run(string name)
    {
        _root = null;
        _app = new PackageApp(_shell.Runtime, Session, _shell.Runtime.Packages.Find(Session, name)!, this);
        _app.Start();
        WaitUntil(() => (_root is not null && _app.IsIdle) || _end is not null);
    }

    private AppElement Find(AppElementKind kind) => All(_root!).First(element => element.Kind == kind);

    private void Post(string kind, AppElementKind element, params object[] values)
    {
        _app!.Post(kind, Find(element).Id, values);
        Wait();
    }

    private void Wait() => WaitUntil(() => _app!.IsIdle);
}
