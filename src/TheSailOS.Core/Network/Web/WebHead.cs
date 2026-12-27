namespace TheSailOS.Core.Network.Web;

/// <param name="Status">Such as 200 or 404.</param>
/// <param name="Reason">What the server says about it.</param>
/// <param name="Headers">What stands before the contents. The case of the names does not matter.</param>
internal sealed record WebHead(int Status, string Reason, IReadOnlyDictionary<string, string> Headers)
{
    /// <summary>What the server wants to be told again. The lines cannot be joined like others, because there are commas in them.</summary>
    public IReadOnlyList<string> Cookies { get; init; } = [];

    public string this[string name] => Headers.GetValueOrDefault(name) ?? "";
}
