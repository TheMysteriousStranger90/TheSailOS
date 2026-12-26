namespace TheSailOS.Core.Network.Remote;

/// <summary>What a browser gets.</summary>
/// <param name="Status">Such as 200.</param>
/// <param name="Type">The kind of the contents.</param>
/// <param name="Body">The contents.</param>
internal sealed record WebServerAnswer(int Status, string Type, string Body)
{
    public string? Location { get; init; }

    public string? Cookie { get; init; }
}
