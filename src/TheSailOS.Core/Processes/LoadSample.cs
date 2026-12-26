namespace TheSailOS.Core.Processes;

/// <param name="ProcessorPercent">How busy all processors were.</param>
/// <param name="UsedMemory">In bytes, what the collector could free included.</param>
/// <param name="TotalMemory">In bytes.</param>
/// <param name="Processes">Each process.</param>
public sealed record LoadSample(double ProcessorPercent, long UsedMemory, long TotalMemory, IReadOnlyList<ProcessLoad> Processes);
