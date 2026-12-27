using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Disks;

/// <summary>A part of something with a bar for its size.</summary>
/// <param name="name">What it is.</param>
/// <param name="detail">More about it.</param>
/// <param name="size">In bytes.</param>
/// <param name="total">The whole, in bytes.</param>
public sealed class UsageViewModel(string name, string detail, double size, double total)
{
    public string Name => name;

    public string Detail => detail;

    public string SizeText => ByteText.Format(size);

    public double Percent => total > 0 ? 100 * size / total : 0;
}
