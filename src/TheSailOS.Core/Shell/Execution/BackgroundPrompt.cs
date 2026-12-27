namespace TheSailOS.Core.Shell.Execution;

/// <summary>For commands nobody sits in front of.</summary>
internal sealed class BackgroundPrompt : IUserPrompt
{
    public string ReadLine(string label) => throw Refuse();

    public string ReadSecret(string label) => throw Refuse();

    private static InvalidOperationException Refuse() => new("a command in the background cannot ask questions");
}
