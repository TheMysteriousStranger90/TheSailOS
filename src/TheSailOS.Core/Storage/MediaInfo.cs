namespace TheSailOS.Core.Storage;

/// <summary>A volume on a stick or a disc that is in the machine.</summary>
/// <param name="Id">What the kernel calls it, for example <c>usb0p0</c>.</param>
/// <param name="Kind">What it is on.</param>
/// <param name="Size">In bytes.</param>
/// <param name="SectorSize">In bytes.</param>
/// <param name="Handle">What the kernel knows it by. The next stick at the same port has the same name but another handle.</param>
public sealed record MediaInfo(string Id, MediaKind Kind, ulong Size, int SectorSize, object Handle);
