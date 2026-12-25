using System.Reflection;

namespace TheSailOS.Core.Tests;

public sealed class ProductInfoTests
{
    [Fact]
    public void Version_ComparedWithAssembly_IsTheSame()
    {
        string? assemblyVersion = typeof(ProductInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        Assert.Equal(ProductInfo.Version, assemblyVersion);
    }
}
