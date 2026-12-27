using TheSailOS.Core.Security;

namespace TheSailOS.Core.Tests.Security;

public sealed class PermissionSetTests
{
    [Theory]
    [InlineData("640", "rw-r-----")]
    [InlineData("755", "rwxr-xr-x")]
    [InlineData("000", "---------")]
    [InlineData("rwx--x--x", "rwx--x--x")]
    public void Parse_DigitsOrLetters_GiveTheSameSet(string text, string expected)
    {
        Assert.Equal(expected, PermissionSet.Parse(text).ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("888")]
    [InlineData("64")]
    [InlineData("wr-r-----")]
    [InlineData("rw-r----")]
    public void TryParse_SomethingElse_Fails(string text)
    {
        Assert.False(PermissionSet.TryParse(text, out _));
    }

    [Fact]
    public void Allows_OwnerWithFewerRightsThanOthers_UsesTheOwnerClassOnly()
    {
        var ownership = new Ownership("anna", Identity.UsersGroup, PermissionSet.Parse("044"));

        Assert.False(ownership.Allows(new Identity("ANNA", [Identity.UsersGroup]), Access.Read));
        Assert.True(ownership.Allows(new Identity("boris", [Identity.UsersGroup]), Access.Read));
    }
}
