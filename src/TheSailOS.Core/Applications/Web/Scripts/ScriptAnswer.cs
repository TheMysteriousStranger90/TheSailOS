namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>What a server has answered to a script. The status is 0 if there is no answer, or none the page may read.</summary>
internal sealed record ScriptAnswer(int Status, string Reason, string Address, string Text)
{
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; } = [];

    public static ScriptAnswer Failed(string reason) => new(0, reason, "", "");
}
