namespace TheSailOS.Desktop.Controls;

/// <summary>A moment on the <see cref="Timeline"/>.</summary>
/// <param name="Day">Written below the first moment of each day.</param>
/// <param name="Weight">How much has changed, from 0.</param>
/// <param name="IsSnapshot">Somebody has marked it: it gets a flag.</param>
/// <param name="IsFaded">It was taken back.</param>
public sealed record TimelineMark(string Day, int Weight, bool IsSnapshot, bool IsFaded);
