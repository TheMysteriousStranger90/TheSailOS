using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Network;

public sealed class CookieTests
{
    private static readonly Uri s_shop = new("https://www.shop.com/cart/list");
    private readonly FakeClock _clock = new();
    private readonly CookieJar _jar;

    public CookieTests() => _jar = new CookieJar(_clock);

    [Theory]
    [InlineData("a=1", "https://www.shop.com/cart/x", "a=1")]
    [InlineData("a=1", "https://www.shop.com/cart", "a=1")]
    [InlineData("a=1", "https://www.shop.com/", "")]
    [InlineData("a=1; Path=/", "https://www.shop.com/", "a=1")]
    [InlineData("a=1; path=/ca", "https://www.shop.com/cart", "")]
    [InlineData("a=1; Path=/", "https://pay.shop.com/", "")]
    [InlineData("a=1; Path=/; Domain=.shop.com", "https://pay.shop.com/", "a=1")]
    [InlineData("a=1; Path=/; Domain=shop.com", "https://myshop.com/", "")]
    [InlineData("a=1; Path=/; Domain=other.com", "https://www.shop.com/", "")]
    [InlineData("a=1; Path=/; Domain=com", "https://www.shop.com/", "")]
    [InlineData("a=1; Path=/; Secure", "http://www.shop.com/", "")]
    [InlineData("a=1; Path=/; Max-Age=0", "https://www.shop.com/", "")]
    [InlineData("a=1; Path=/; Max-Age=60; Expires=Thu, 01 Jan 1970 00:00:00 GMT", "https://www.shop.com/", "a=1")]
    [InlineData("a=1; Path=/; Expires=Thu, 01-Jan-1970 00:00:00 GMT", "https://www.shop.com/", "")]
    [InlineData("__Host-a=1; Path=/", "https://www.shop.com/", "")]
    [InlineData("__Host-a=1; Path=/; Secure", "https://www.shop.com/", "__Host-a=1")]
    [InlineData("a=1; Path=/; SameSite=None", "https://www.shop.com/", "")]
    [InlineData("a = b=c ; Path=/", "https://www.shop.com/", "a=b=c")]
    public void Set_OneCookie_IsToldOnlyWhereItBelongs(string cookie, string address, string expected)
    {
        _jar.Set(s_shop, null, cookie);

        Assert.Equal(expected, _jar.GetHeader(new Uri(address), null, isPage: true, isSending: false));
    }

    [Theory]
    [InlineData("Strict", false, "")]
    [InlineData("Lax", false, "a=1")]
    [InlineData("Lax", true, "")]
    [InlineData("None; Secure", true, "a=1")]
    public void GetHeader_FromAnotherSite_DependsOnTheReach(string reach, bool isSending, string expected)
    {
        _jar.Set(s_shop, null, $"a=1; Path=/; SameSite={reach}");
        var other = new Uri("https://other.com/");

        Assert.Equal(expected, _jar.GetHeader(s_shop, other, isPage: true, isSending));

        // A picture in the page of somebody else never says who looks at it.
        Assert.Equal("", _jar.GetHeader(s_shop, other, isPage: false, isSending: false));
        _jar.Set(s_shop, other, "track=1; Path=/; SameSite=None; Secure");
        Assert.Equal(1, _jar.Count);
    }

    [Fact]
    public void Script_CannotSeeOrReplaceHiddenOnes()
    {
        _jar.Set(s_shop, null, "session=secret; Path=/; HttpOnly");
        _jar.Set(s_shop, s_shop, "session=stolen; Path=/", isScript: true);
        _jar.Set(s_shop, s_shop, "mine=1; Path=/; HttpOnly", isScript: true);
        _jar.Set(s_shop, s_shop, "seen=1; Path=/", isScript: true);

        Assert.Equal("seen=1", _jar.GetVisible(s_shop));
        Assert.Equal("session=secret; seen=1", _jar.GetHeader(s_shop, s_shop, isPage: false, isSending: false));
    }

    [Fact]
    public void Set_NoEncryption_DoesNotReplaceASecureOne()
    {
        _jar.Set(s_shop, null, "a=1; Path=/; Secure");
        _jar.Set(new Uri("http://www.shop.com/"), null, "a=evil; Path=/");

        Assert.Equal("a=1", _jar.GetHeader(s_shop, null, isPage: true, isSending: false));
    }

    [Fact]
    public void Set_TooMany_TheOldestGo()
    {
        for (int i = 0; i < 3000; i++)
        {
            _jar.Set(new Uri($"https://s{i % 40}.example{i % 40}.com/"), null, $"n{i}=1; Path=/");
        }

        Assert.Equal(1500, _jar.Count);
        Assert.Contains("n2999=1", _jar.GetHeader(new Uri($"https://s{2999 % 40}.example{2999 % 40}.com/"), null, isPage: true, isSending: false), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("www.example.com", "example.com")]
    [InlineData("a.b.example.co.uk", "example.co.uk")]
    [InlineData("anna.github.io", "anna.github.io")]
    [InlineData("x.anna.github.io", "anna.github.io")]
    [InlineData("localhost", "localhost")]
    [InlineData("192.168.1.5", "192.168.1.5")]
    public void GetName_Server_IsWhatSomebodyOwns(string host, string expected) => Assert.Equal(expected, WebSite.GetName(host));

    [Fact]
    public void Profile_KeepsWhatLasts_UntilItIsCleared()
    {
        using var volume = new TemporarySystem();
        var session = new ShellSession(volume.System.Users, "anna");
        var list = new CookieList(volume.System.Files);
        var first = new WebProfile(list, session, _clock);
        first.Load();
        first.Cookies.Set(s_shop, null, "a=1; Path=/; Max-Age=1000; HttpOnly; Secure; Domain=shop.com; SameSite=Strict");
        first.Cookies.Set(s_shop, null, "b=2; Path=/");
        first.Save(keeps: true);

        var second = new WebProfile(list, session, _clock);
        second.Load();
        Assert.Equal(first.Cookies.GetLasting(), second.Cookies.GetLasting());
        Assert.Equal("a=1", second.Cookies.GetHeader(new Uri("https://pay.shop.com/"), null, isPage: true, isSending: false));

        second.Clear();
        Assert.Empty(list.Load(session));
        Assert.Equal("", second.Cookies.GetHeader(s_shop, null, isPage: true, isSending: false));
    }
}
