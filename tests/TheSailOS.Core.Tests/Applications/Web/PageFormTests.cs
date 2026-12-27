using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Core.Tests.Applications.Web;

public sealed class PageFormTests
{
    private static readonly Uri s_address = new("https://example.com/a/b.html?old=1");

    [Theory]
    [InlineData("<input name=a value=1><input value=2><input name=c disabled value=3><input name=d value='x y&ü'>", "a=1&d=x+y%26%C3%BC")]
    [InlineData("<input type=checkbox name=a checked><input type=checkbox name=b><input type=checkbox name=c value=7 checked>", "a=on&c=7")]
    [InlineData("<input type=radio name=r value=1><input type=radio name=r value=2 checked>", "r=2")]
    [InlineData("<select name=s><option>One<option value=2 selected>Two</select><select name=t><option disabled>x<option>First </select>", "s=2&t=First")]
    [InlineData("<select name=m multiple><option selected>a<option>b<option selected>c</select><select name=n multiple><option>a</select>", "m=a&m=c")]
    [InlineData("<textarea name=t>a\nb</textarea><input type=hidden name=h value=1><button name=b value=1>x</button><input type=submit name=s>", "t=a%0D%0Ab&h=1")]
    [InlineData("<fieldset disabled><input name=a></fieldset><input type=file name=f>", "")]
    public void CreateRequest_Fields_AreSentLikeInABrowser(string fields, string expected)
    {
        (WebPage page, HtmlNode form) = Read($"<form action='/go?x=1#y'>{fields}</form>");

        PageRequest request = PageForm.CreateRequest(page, form, null)!;

        Assert.Equal("https://example.com/go?" + expected, request.Address!.AbsoluteUri);
        Assert.Null(request.Body);
    }

    [Fact]
    public void CreateRequest_Button_MayLeadSomewhereElse()
    {
        (WebPage page, HtmlNode form) = Read("<form method=POST><input name=a value=1></form><input form=f name=out value=2><button form=f name=b value=3 formaction=/other formtarget=_blank>x</button>", "f");
        HtmlNode button = page.Root.Find("button")!;

        PageRequest usual = PageForm.CreateRequest(page, form, null)!;
        PageRequest other = PageForm.CreateRequest(page, form, button)!;

        Assert.Equal((s_address.AbsoluteUri, "a=1&out=2", false), (usual.Address!.AbsoluteUri, usual.Body, usual.IsNewTab));
        Assert.Equal(("https://example.com/other", "a=1&out=2&b=3", true), (other.Address!.AbsoluteUri, other.Body, other.IsNewTab));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:anna@example.com")]
    [InlineData("file:///System/users.db")]
    public void CreateRequest_NoWebAddress_GoesNowhere(string action)
    {
        (WebPage page, HtmlNode form) = Read($"<form action='{action}'></form>");

        Assert.Null(PageForm.CreateRequest(page, form, null));
    }

    [Theory]
    [InlineData("<input required>", false)]
    [InlineData("<input required value=x>", true)]
    [InlineData("<input type=email value=anna>", false)]
    [InlineData("<input type=email value=anna@example.com>", true)]
    [InlineData("<input type=number min=2 max=5 value=6>", false)]
    [InlineData("<input pattern='[0-9]{3}' value=1234>", false)]
    [InlineData("<input pattern='(' value=1234>", true)]
    [InlineData("<input type=checkbox required>", false)]
    [InlineData("<select required><option value=''>-</select>", false)]
    [InlineData("<input required disabled>", true)]
    public void IsValid_Field_SaysWhatThePageAsksFor(string field, bool expected)
    {
        (_, HtmlNode form) = Read($"<form>{field}</form>");

        Assert.Equal(expected, PageForm.IsValid(PageForm.GetFields(form).Single()));
    }

    [Fact]
    public void Lay_Fields_StandInTheLine()
    {
        (WebPage page, _) = Read("<form>Name <input id=i size=10> <button>Go now</button><br><textarea style='width:100%'></textarea><input type=hidden name=h></form>");

        PageLayout layout = page.Lay(new SquareLetters(), 600, static _ => null);

        PageFragment[] controls = [.. layout.Controls];
        Assert.Equal([PageControlKind.Line, PageControlKind.Button, PageControlKind.Text], controls.Select(static control => control.Control!.Kind));
        Assert.Equal("Go now", controls[1].Text);
        Assert.True(controls[1].X > controls[0].X + controls[0].Width);
        Assert.InRange(controls[2].Width, 500, 600);
        Assert.Same(controls[0].Control!.Node, layout.FindNode(controls[0].X + 3, controls[0].Y + 3));
    }

    private static (WebPage Page, HtmlNode Form) Read(string html, string? id = null)
    {
        WebPage page = WebPage.Parse(s_address, html);
        HtmlNode form = page.Root.Find("form")!;
        if (id is not null)
        {
            form.SetAttribute("id", id);
        }

        return (page, form);
    }
}
