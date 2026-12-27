using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Applications.Web;

public sealed class ScriptTests
{
    [Theory]
    [InlineData("document.getElementById('out').textContent = 1 + 2", "3")]
    [InlineData("let e = document.createElement('b'); e.append('x', document.createTextNode('y')); show(e.outerHTML)", "<b>xy</b>")]
    [InlineData("document.body.innerHTML += '<p class=\"a b\">hi</p>'; show(document.querySelector('p.a').classList.length)", "2")]
    [InlineData("show([...document.querySelectorAll('li')].map(x => x.textContent).join())", "one,two,three")]
    [InlineData("show(document.querySelector('ul > li:nth-child(2n+2)').textContent + document.querySelector('li:last-of-type').textContent)", "twothree")]
    [InlineData("let l = document.querySelector('li'); show([l.nextElementSibling.textContent, l.parentNode.tagName, l.closest('body').nodeName, l.matches('ul li')].join())", "two,UL,BODY,true")]
    [InlineData("let u = document.querySelector('ul'); u.insertBefore(u.lastElementChild, u.firstElementChild); show(u.children[0].textContent + u.children.length)", "three3")]
    [InlineData("let o = document.getElementById('out'); o.style.backgroundColor = 'red'; o.style.setProperty('color', 'blue'); show(o.getAttribute('style'))", "background-color: red; color: blue;")]
    [InlineData("let o = document.getElementById('out'); o.dataset.someName = 5; show(o.getAttribute('data-some-name') + Object.keys(o.dataset))", "5someName")]
    [InlineData("document.title = 'New'; show(document.title)", "New")]
    [InlineData("let t = document.createElement('template'); t.innerHTML = '<i>1</i>'; show(t.content.cloneNode(true).firstChild.outerHTML + t.innerHTML + t.children.length)", "<i>1</i><i>1</i>0")]
    [InlineData("show(new DOMParser().parseFromString('<p>q</p>', 'text/html').querySelector('p').textContent)", "q")]
    [InlineData("show(location.pathname + location.host + new URL('../c?x=1#y', location.href).href)", "/a/b.htmlexample.comhttps://example.com/c?x=1#y")]
    [InlineData("let p = new URLSearchParams('a=1&b=x%20y'); p.append('c', 'ä&'); show(p.toString() + p.get('b'))", "a=1&b=x+y&c=%C3%A4%26x y")]
    [InlineData("show(btoa('hello') + atob('aGk='))", "aGVsbG8=hi")]
    [InlineData("show(typeof BigInt + typeof $ + navigator.language + navigator.languages.length)", "undefinedundefinedit2")]
    [InlineData("show(new TextDecoder().decode(new TextEncoder().encode('море')))", "море")]
    [InlineData("localStorage.setItem('k', 'v'); localStorage.n = 2; show(localStorage.getItem('k') + localStorage.n + localStorage.length + ('q' in localStorage))", "v22false")]
    [InlineData("show(getComputedStyle(document.getElementById('out')).display + matchMedia('(min-width: 100px)').matches)", "blocktrue")]
    [InlineData("let a = document.createElement('a'); a.href = '/x?y'; show(a.href + a.pathname + a.search)", "https://example.com/x?y/x?y")]
    [InlineData("var r = document.querySelector('ul').getBoundingClientRect(); show(r.width > 100 && r.height > 30)", "true")]
    [InlineData("show(document instanceof Document && document.body instanceof HTMLElement && document.createElement('a') instanceof HTMLAnchorElement)", "true")]
    [InlineData("show(new Date(2026, 0, 1).toISOString())", "2025-12-31T22:00:00.000Z")]
    [InlineData("show(document.body.contains(document.querySelector('li')) + ' ' + document.contains(document.body) + document.documentElement.parentNode.nodeName)", "true true#document")]
    [InlineData("show('' + new Function('a', 'b', 'return a + b')(1, 2) + eval('var made = 4; made * 2') + made + (() => {}).constructor('return 5')())", "3845")]
    [InlineData("try { eval('1' + '+1'.repeat(5000)); show('bad') } catch (e) { show('good') }", "good")]
    [InlineData("const s = new CSSStyleSheet(); s.replaceSync('ul { display: none }'); document.adoptedStyleSheets = [s]; show(getComputedStyle(document.querySelector('ul')).display)", "none")]
    [InlineData("show(document.querySelectorAll('li:not(:first-child, :last-child), p:hover, :is(ul, ol) > li:not(:nth-child(n+2))').length)", "2")]
    public void Script_UsesThePage_AsInABrowser(string script, string expected)
    {
        using var page = new PageHarness($"<body><ul><li>one<li>two<li>three</ul><div id=out></div><script>function show(x) {{ document.getElementById('out').textContent = x }}</script><script>{script}</script>");

        Assert.Equal("", page.Errors);
        Assert.Equal(expected, page.Output);
    }

    [Fact]
    public void Script_ChangesThePage_ItIsLaidOutAgain()
    {
        using var page = new PageHarness("<body><p id=out>old</p><noscript>none</noscript><script>document.getElementById('out').textContent = 'new'</script>");

        Assert.Equal("new", string.Concat(page.Runtime.Layout!.Find("new").Select(static _ => "new")));
        Assert.Empty(page.Runtime.Layout.Find("none"));
        Assert.True(page.Changes > 0);
    }

    [Fact]
    public void Events_GoDownAndUp_AndCanBeStopped()
    {
        using var page = new PageHarness("""
            <body><div id=a><a id=b href="/next"><i id=c>x</i></a></div><div id=out></div><script>
            const log = [], out = document.getElementById('out'), on = (id, name, capture) => document.getElementById(id).addEventListener('click', e => { log.push(name + e.eventPhase); out.textContent = log.join() }, capture);
            on('a', 'A', true); on('a', 'a'); on('b', 'b'); on('c', 'c');
            window.addEventListener('click', e => { log.push(e.target.id + (e instanceof MouseEvent) + e.clientX); out.textContent = log.join(); e.preventDefault() });
            </script>
            """);

        page.Click("c");

        Assert.Equal("A1,c2,b3,a3,ctrue5", page.Output);
        Assert.Empty(page.Requests);
    }

    [Fact]
    public void Click_NobodyPreventsIt_FollowsTheLink()
    {
        using var page = new PageHarness("<body><a id=b href='../next#x' onclick=\"document.getElementById('out').textContent = this.id + event.type\"><i id=c>x</i></a><div id=out></div>");

        page.Click("c");

        Assert.Equal("bclick", page.Output);
        Assert.Equal("https://example.com/next#x", Assert.Single(page.Requests).Address!.AbsoluteUri);
    }

    [Fact]
    public void InlineHandler_ReturnsFalse_NothingHappens()
    {
        using var page = new PageHarness("<body><a id=b href='/next' onclick='return false'>x</a><a id=c href='javascript:document.getElementById(\"b\").textContent=7'>y</a>");

        page.Click("b").Click("c");

        Assert.Empty(page.Requests);
        Assert.Equal("7", page.Find("b").InnerText);
    }

    [Fact]
    public void Scripts_OfAllKinds_RunInTheRightOrder()
    {
        using var server = new WebServer();
        server.Add("/one.js", "log('one')", "Content-Type: text/javascript");
        server.Add("/late.js", "log('late')", "Content-Type: text/javascript");
        server.Add("/part.js", "export const name = 'part'; export default x => log(x)", "Content-Type: text/javascript");
        server.Add("/added.js", "log('added')", "Content-Type: text/javascript");
        using var page = new PageHarness("""
            <body><div id=out></div><script>
            const all = []; function log(x) { all.push(x + ':' + document.readyState[0]); document.getElementById('out').textContent = all.join(' ') }
            document.addEventListener('DOMContentLoaded', () => log('ready')); window.onload = () => log('load');
            </script><script defer src=/late.js></script><script type=module>import say, { name } from './part.js'; say(name)</script>
            <script src=/one.js></script><script>document.write('<b id=w>w</b><script>log("written")<\/script>')</script><script src=/missing.js onerror="log('missing')"></script>
            <script>let s = document.createElement('script'); s.src = '/added.js'; s.onload = () => log('loaded'); document.head.append(s); let t = document.createElement('script'); t.textContent = "log('now')"; document.body.append(t)</script>
            """, server["/"], isLocal: true);

        SpinWait.SpinUntil(() => page.Output.Contains("loaded", StringComparison.Ordinal), 10_000);

        Assert.Equal("", page.Errors);
        string[] ran = page.Output.Split(' ');
        Assert.Equal(["one:l", "written:l", "missing:l", "now:l", "late:i", "part:i", "ready:i", "load:c"], ran.Where(static each => !each.StartsWith("added", StringComparison.Ordinal) && !each.StartsWith("loaded", StringComparison.Ordinal)));
        Assert.Contains(ran, static each => each.StartsWith("added", StringComparison.Ordinal));
        Assert.Equal("w", page.Find("w").InnerText);
    }

    [Fact]
    public void Timers_AndPromises_RunLater()
    {
        using var page = new PageHarness("""
            <body><div id=out></div><script>
            const log = []; const say = x => { log.push(x); document.getElementById('out').textContent = log.join('') };
            setTimeout(say, 1500, 'd'); let n = 0; const id = setInterval(() => { say(n); if (++n == 3) clearInterval(id) }, 5);
            (async () => { say('a'); await null; say('c') })(); say('b');
            </script>
            """);

        page.WaitFor("abc012d");
    }

    [Fact]
    public void Error_InOneScript_TheOthersRun()
    {
        using var page = new PageHarness("<body><div id=out></div><script>window.onerror = () => {}; nothing.x</script><script>syntax error here</script><script>document.getElementById('out').textContent = 'ok'</script>");

        Assert.Equal("ok", page.Output);
        Assert.Contains("nothing", page.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public void Box_IsClicked_TheScriptMayRefuse()
    {
        using var page = new PageHarness("""
            <body><label id=l>Yes <input type=checkbox id=a></label><input type=checkbox id=b onclick="return false">
            <input type=radio name=r id=r1 checked><input type=radio name=r id=r2><div id=out></div><script>
            let n = ''; document.addEventListener('change', e => { n += e.target.id + e.target.checked; document.getElementById('out').textContent = n });
            </script>
            """);

        page.Click("l").Click("b").Click("r2").Click("r2");

        Assert.Equal("atruer2true", page.Output);
        Assert.False(PageForm.IsChosen(page.Find("b")));
        Assert.False(PageForm.IsChosen(page.Find("r1")));
    }

    [Fact]
    public void Typing_IsHeard_AndValuesCanBeSet()
    {
        using var page = new PageHarness("""
            <body><input id=a><select id=s><option value=1>One<option value=2>Two</select><textarea id=t>x</textarea><div id=out></div><script>
            const $ = id => document.getElementById(id);
            $('a').addEventListener('input', e => { $('out').textContent = e.target.value.toUpperCase(); $('t').value = 'set' });
            $('s').onchange = () => { $('out').textContent = $('s').value + $('s').selectedIndex + $('s').selectedOptions[0].text };
            $('a').onkeydown = e => { if (e.key == 'q') $('out').textContent = 'q' + e.keyCode };
            </script>
            """);

        page.Runtime.Type(page.Find("a"), "abc");
        Assert.Equal("ABC", page.Wait().Output);
        PageControl area = page.Runtime.Layout!.Controls.Select(static fragment => fragment.Control!).Single(static control => control.Kind == PageControlKind.Text);
        Assert.Equal(("set", 1), (area.Value, area.Stamp));

        page.Runtime.Choose(page.Find("s"), 1);
        Assert.Equal("21Two", page.Wait().Output);
        page.Runtime.Press(page.Find("a"), "q", "KeyQ", isDown: true);
        Assert.Equal("q81", page.Wait().Output);
    }

    [Fact]
    public void Dialogs_AreAnswered_ButNotForEver()
    {
        using var page = new PageHarness("<body><div id=out></div><script>alert('a'); let c = confirm('b'), p = prompt('c', 'd'); for (let i = 0; i < 100; i++) alert(i); document.getElementById('out').textContent = c + p</script>");

        Assert.Equal("true", page.Output);
        Assert.Equal(5, page.Questions.Count);
        Assert.Equal(new PageQuestion(PageQuestionKind.Text, "c", "d"), page.Questions.ElementAt(2));
    }

    [Fact]
    public void History_ChangesTheAddress_OnlyOnTheSameServer()
    {
        using var page = new PageHarness("""
            <body><div id=out></div><script>
            history.pushState({ n: 1 }, '', '/new?x'); let s = location.pathname + history.state.n;
            try { history.pushState(null, '', 'https://bank.example/') } catch (e) { s += 'no' }
            onpopstate = e => { document.getElementById('out').textContent = location.pathname + JSON.stringify(e.state) };
            document.getElementById('out').textContent = s;
            </script>
            """);

        Assert.Equal("/new1no", page.Output);
        PageRequest request = Assert.Single(page.Requests);
        Assert.Equal((PageRequestKind.Rename, "{\"n\":1}"), (request.Kind, request.State));
        page.Runtime.MoveTo(new Uri("https://example.com/a/b.html"), "{\"n\":7}", isMove: true);
        Assert.Equal("/a/b.html{\"n\":7}", page.Wait().Output);
    }

    [Fact]
    public void Observer_AndOwnElements_HearOfChanges()
    {
        using var page = new PageHarness("""
            <body><x-count start=3></x-count><div id=out></div><script>
            class Count extends HTMLElement { static observedAttributes = ['start']; connectedCallback() { this.innerHTML = '<b>' + this.getAttribute('start') + '</b>' } attributeChangedCallback(n, a, b) { this.last = a + '>' + b } }
            customElements.define('x-count', Count);
            const first = document.querySelector('x-count'), second = document.createElement('x-count'), third = new Count();
            new MutationObserver(list => { document.getElementById('out').textContent = list.length + list[0].type + first.textContent + first.last + second.textContent + (third instanceof Count) }).observe(document.body, { childList: true });
            second.setAttribute('start', 4); document.body.append(second); first.setAttribute('start', 5);
            </script>
            """);

        Assert.Equal("", page.Errors);
        Assert.Equal("1childList33>54true", page.Output);
    }

    [Fact]
    public void Window_OpensOnlyAfterAClick()
    {
        using var page = new PageHarness("<body><button id=b onclick=\"open('/pop')\">x</button><script>open('/ad')</script>");
        Assert.Empty(page.Requests);

        page.Click("b");

        Assert.True(Assert.Single(page.Requests).IsNewTab);
    }

    [Fact]
    public void WithoutScripts_FormsStillWork()
    {
        using var page = new PageHarness("<body><noscript id=n>none</noscript><form action=/go><input name=q id=q><button id=b>Go</button></form><script>document.body.textContent = ''</script>", runsScripts: false);
        page.Runtime.Type(page.Find("q"), "a b");

        page.Click("b");

        Assert.NotEmpty(page.Runtime.Layout!.Find("none"));
        Assert.Equal("https://example.com/go?q=a+b", Assert.Single(page.Requests).Address!.AbsoluteUri);
    }

    [Fact]
    public void Fetch_OwnServer_SendsAndReads()
    {
        using var server = new WebServer();
        server.Add("/data", "{\"n\": 5}", "Content-Type: application/json", "X-Own: yes", "Set-Cookie: s=1; HttpOnly");
        server.Add("/send", "ok");
        using var page = new PageHarness("""
            <body><div id=out></div><script>
            (async () => {
              const r = await fetch('data'); const j = await r.json();
              const s = await fetch('/send', { method: 'POST', body: JSON.stringify({ a: 'ä' }), headers: { 'Content-Type': 'application/json', 'X-Token': 't', 'Host': 'evil', 'Cookie': 'evil=1' } });
              const m = await fetch('/missing');
              const x = new XMLHttpRequest(); x.open('GET', '/data'); x.responseType = 'json';
              x.onload = () => { document.getElementById('out').textContent = [j.n, r.headers.get('x-own'), r.headers.get('set-cookie'), await_(s), m.status + '' + m.ok, x.response.n, x.status, document.cookie].join() }; x.send();
              function await_(s) { return s.ok }
            })().catch(e => { document.getElementById('out').textContent = e });
            </script>
            """, server["/"], isLocal: true);

        page.WaitFor("5,yes,,true,404false,5,200,");

        string sent = server.Requests.Single(static request => request.StartsWith("POST", StringComparison.Ordinal));
        Assert.Contains("X-Token: t", sent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"Host: 127.0.0.1:{server.Port}\n", sent, StringComparison.Ordinal);
        Assert.Contains("Cookie: s=1\n", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("evil", sent, StringComparison.Ordinal);
        Assert.Contains("Origin: http://127.0.0.1", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void Fetch_OtherServer_OnlyIfItAllowsIt()
    {
        using var server = new WebServer();
        using var other = new WebServer();
        other.Add("/open", "open", "Access-Control-Allow-Origin: *", "X-Secret: 1");
        other.Add("/closed", "closed");
        other.Add("/own", "own", $"Access-Control-Allow-Origin: http://127.0.0.1:{server.Port}", "Access-Control-Allow-Headers: x-a");
        server.AddStatus("/away", "302 Found", $"Location: {other["/closed"]}");
        using var page = new PageHarness($$"""
            <body><div id=out></div><script>
            const get = (u, o) => fetch(u, o).then(r => r.text().then(t => t + r.headers.get('x-secret')), () => 'no');
            Promise.all([get('{{other["/open"]}}'), get('{{other["/closed"]}}'), get('/away'), get('{{other["/own"]}}', { headers: { 'X-A': 1 } }), get('{{other["/own"]}}', { method: 'PUT' }), get('file:///etc/passwd')])
              .then(all => { document.getElementById('out').textContent = all.join() });
            </script>
            """, server["/"], isLocal: true);

        page.WaitFor("opennull,no,no,ownnull,no,no");

        Assert.DoesNotContain(other.Requests, static request => request.StartsWith("PUT", StringComparison.Ordinal));
        Assert.DoesNotContain(other.Requests, static request => request.Contains("Cookie", StringComparison.Ordinal));
    }

    [Fact]
    public void Fetch_PageFromTheInternet_CannotReachTheHouse()
    {
        using var server = new WebServer();
        server.Add("/", "router", "Access-Control-Allow-Origin: *");
        using var page = new PageHarness($"<body><div id=out></div><script>fetch('{server["/"]}').then(() => 'yes', () => 'no').then(x => {{ document.getElementById('out').textContent = x }})</script>", new Uri("http://example.com/"));

        page.WaitFor("no");
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData("for (;;);")]
    [InlineData("function f() { return f() + 1 } f()")]
    [InlineData("let a = []; for (;;) a.push(new Array(100000).fill(a.length))")]
    [InlineData("let s = 'x'; for (;;) s += s")]
    [InlineData("for (;;) document.body.append(document.createElement('p'))")]
    [InlineData("let e = document.body; for (;;) { const d = document.createElement('div'); e.append(d); e = d }")]
    [InlineData("document.addEventListener('click', () => document.body.click()); document.body.click()")]
    [InlineData("const o = new MutationObserver(() => document.body.append('x')); o.observe(document.body, { childList: true }); document.body.append('y')")]
    [InlineData("(function f() { Promise.resolve().then(f) })()")]
    [InlineData("new Uint8Array(2e9)")]
    [InlineData("for (let i = 0; i < 1e6; i++) setTimeout(() => {}, 1e6)")]
    [InlineData("document.body.innerHTML = '<div>'.repeat(1e6)")]
    [InlineData("Array.prototype.push = Map.prototype.get = Array.prototype.map = () => { throw 1 }; document.querySelector('div')")]
    [InlineData("addEventListener('load', function f() { dispatchEvent(new Event('load')) })")]
    [InlineData("class X extends HTMLElement { constructor() { super(); new X() } } customElements.define('x-x', X); new X()")]
    [InlineData("document.write('<script>document.write(document.currentScript.outerHTML)<\\/script>'.repeat(50))")]
    public void HostileScript_IsStopped_AndThePageCanBeRead(string script)
    {
        using var page = new PageHarness($"<body><p id=out>text</p><a id=b href=/next>x</a><script>{script}</script>");

        page.Click("b");

        Assert.NotEmpty(page.Lay().Find("text"));
        Assert.Contains(page.Requests, static request => request.Address?.AbsolutePath == "/next");
    }

    [Fact]
    public void Recursion_WithoutEnd_CanBeCaught()
    {
        using var page = new PageHarness("<body><p id=out></p><script>let n = 0; function f() { n++; return f() + 1 } try { f() } catch (e) { document.getElementById('out').textContent = e.name + (n > 50) }</script>");

        Assert.Equal("RangeErrortrue", page.Output);
        Assert.Equal("", page.Errors);
    }

    [Fact]
    public void Script_TakesTooLong_ThePageIsLoadedAllTheSame()
    {
        using var page = new PageHarness("<body><p id=out>text</p><script>addEventListener('load', () => { document.getElementById('out').textContent = 'loaded' })</script><script>for (;;);</script>");

        page.WaitFor("loaded");
    }

    [Fact]
    public void Script_TakesTooLongAgainAndAgain_AllOfThemEnd()
    {
        using var page = new PageHarness("<body><p id=out>text</p><button id=b onclick='for (;;);'>x</button><script>setInterval(() => {}, 20)</script>");

        page.Click("b").Click("b").Click("b");
        page.Runtime.Click(page.Find("b"), 1, 1, isNewTab: false);

        Assert.Equal(3, page.Runtime.Messages.Count(static message => message.Contains("too long", StringComparison.Ordinal)));
    }

    [Fact]
    public void HostileScript_DeepExpression_IsRefused()
    {
        using var page = new PageHarness($"<body><p id=out>text</p><script>{string.Join('+', Enumerable.Repeat("1", 20_000))}</script><script>1n ** 5n</script>");

        Assert.Contains("too deep", page.Errors, StringComparison.Ordinal);
        Assert.Contains("any length", page.Errors, StringComparison.Ordinal);
    }
}
