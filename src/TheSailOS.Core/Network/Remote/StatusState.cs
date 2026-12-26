namespace TheSailOS.Core.Network.Remote;

/// <summary>How the system is doing, in words.</summary>
/// <param name="UserName">Who looks at it.</param>
/// <param name="Meters">What can be full: the processor, the memory, the disk.</param>
/// <param name="Facts">Everything else that is worth a line.</param>
/// <param name="Services">The services and whether they run.</param>
/// <param name="Connections">Who is logged in from other machines, as far as the user may know.</param>
/// <param name="Events">The last warnings, for administrators only.</param>
internal sealed record StatusState(
    string UserName,
    IReadOnlyList<StatusMeter> Meters,
    IReadOnlyList<(string Name, string Value)> Facts,
    IReadOnlyList<(string Name, bool IsRunning)> Services,
    IReadOnlyList<string> Connections,
    IReadOnlyList<string> Events);
