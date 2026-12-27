namespace TheSailOS.Core.Processes;

/// <param name="Process">The process.</param>
/// <param name="Percent">Its share of one processor.</param>
public sealed record ProcessLoad(SailProcess Process, double Percent);
