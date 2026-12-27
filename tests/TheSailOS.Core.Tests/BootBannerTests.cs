namespace TheSailOS.Core.Tests;

public sealed class BootBannerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(80)]
    [InlineData(160)]
    public void Render_AnyWidth_NeverExceedsTheConsole(int width)
    {
        IReadOnlyList<string> lines = BootBanner.Render(width);

        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.True(line.Length < width || line.Length <= 1, $"'{line}' is too long"));
    }

    [Fact]
    public void Render_WideConsole_CentersTheLogoAndShowsTheVersion()
    {
        IReadOnlyList<string> lines = BootBanner.Render(120);

        Assert.StartsWith("     ", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, line => line.Contains(ProductInfo.Version, StringComparison.Ordinal));
    }

    [Fact]
    public void Render_NarrowConsole_FallsBackToPlainText()
    {
        IReadOnlyList<string> lines = BootBanner.Render(40);

        string line = Assert.Single(lines);
        Assert.Contains(ProductInfo.Name, line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Render_NonPositiveWidth_Throws(int width)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BootBanner.Render(width));
    }
}
