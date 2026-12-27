namespace TheSailOS.Core.Storage;

/// <summary>What a copy consists of. The rights for all of it were checked.</summary>
/// <param name="From">The file or directory.</param>
/// <param name="To">What it will be called.</param>
/// <param name="Items">Everything in it, directories before their contents.</param>
internal sealed record CopyPlan(SailPath From, SailPath To, IReadOnlyList<CopyItem> Items)
{
    public long Size { get; } = Items.Sum(static item => item.Size);

    /// <summary>Where a part of it belongs, if the whole is somewhere else.</summary>
    public SailPath Place(CopyItem item, SailPath whole) => SailPath.Parse(whole.Value + item.Path.Value[From.Value.Length..]);
}
