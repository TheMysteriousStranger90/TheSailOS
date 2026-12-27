using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests;

/// <summary>Somebody who is logged in on the desktop, without a screen.</summary>
internal sealed class LoggedInDesktop : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    private static readonly ThreadLocal<UiThreadContext> s_context = new(() => new UiThreadContext());

    /// <param name="name">The user.</param>
    /// <param name="password">The password.</param>
    /// <param name="prepare">Called before the login.</param>
    public LoggedInDesktop(string name, string password, Action<TestDesktop>? prepare = null)
    {
        prepare?.Invoke(Test);
        SynchronizationContext.SetSynchronizationContext(s_context.Value);
        Root = new RootViewModel(Test.Context);
        Root.SignIn!.Name = name;
        Root.SignIn.Password = password;
        Root.SignIn.SubmitCommand.Execute(null);
        WaitUntil(() => Root.Desktop is not null);
    }

    public TestDesktop Test { get; } = new();

    public RootViewModel Root { get; }

    public DesktopViewModel Desktop => Root.Desktop!;

    /// <summary>Does what the UI thread would do meanwhile.</summary>
    public static void WaitUntil(Func<bool> condition)
    {
        long end = Environment.TickCount64 + (long)s_timeout.TotalMilliseconds;
        s_context.Value!.Run();
        while (!condition())
        {
            Assert.True(Environment.TickCount64 < end, "It did not happen in time.");
            Thread.Sleep(1);
            s_context.Value.Run();
        }
    }

    /// <summary>Opens an application from the menu and gives its view model.</summary>
    public T Open<T>(string id)
    {
        Desktop.ShowApplication(AppCatalog.Find(id)!);
        return Desktop.Windows.Select(window => window.Content).OfType<T>().Last();
    }

    /// <summary>Waits for a question and answers it with yes, after typing a text if there is one.</summary>
    public void Accept(string? input = null)
    {
        WaitUntil(() => Root.Dialog is not null);
        if (input is not null)
        {
            Root.Dialog!.Input = input;
        }

        DialogViewModel dialog = Root.Dialog!;
        dialog.AcceptCommand.Execute(null);
        WaitUntil(() => Root.Dialog != dialog);
    }

    public void Dispose() => Test.Dispose();
}
