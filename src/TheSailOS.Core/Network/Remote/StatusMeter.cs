namespace TheSailOS.Core.Network.Remote;

/// <param name="Name">What it is.</param>
/// <param name="Percent">How full it is.</param>
/// <param name="Text">The same in numbers.</param>
internal sealed record StatusMeter(string Name, int Percent, string Text);
