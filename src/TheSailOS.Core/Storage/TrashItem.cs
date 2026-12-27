namespace TheSailOS.Core.Storage;

/// <param name="Id">Its name in the trash.</param>
/// <param name="Origin">Where it was.</param>
/// <param name="Deleted">When it was deleted, in local time.</param>
/// <param name="Entry">What it is.</param>
public sealed record TrashItem(int Id, SailPath Origin, DateTime Deleted, FileEntry Entry);
