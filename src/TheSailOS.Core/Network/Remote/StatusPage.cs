using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Network.Remote;

/// <summary>The status page as HTML, in the colours of the desktop.</summary>
internal static class StatusPage
{
    public const string Style = """
        :root { color-scheme: dark light; --sky: #202023; --water: #1a1a1e; --sail: #68217a; --text: #f7fafc; --muted: #a3aab6; --line: #38383c; --light: #c084fc; --bad: #f08a9b }
        @media (prefers-color-scheme: light) { :root { --sky: #ebf3fc; --water: #ffffff; --sail: #1363d2; --text: #202023; --muted: #4a5568; --line: #bfdcf3; --light: #0d47a1; --bad: #b3203a } }
        * { box-sizing: border-box }
        body { margin: 0; min-height: 100vh; background: linear-gradient(var(--sky), var(--water)); color: var(--text); font: 17px/1.5 Lora, Cambria, Georgia, "Times New Roman", serif }
        header { display: flex; align-items: center; gap: 14px; padding: 18px clamp(16px, 5vw, 56px); border-bottom: 1px solid var(--line) }
        header img { width: 34px; height: 34px }
        header h1 { flex: 1; margin: 0; font-size: 22px }
        header span { color: var(--muted) }
        main { max-width: 1000px; margin: 0 auto; padding: 28px clamp(16px, 5vw, 56px) 60px }
        h2 { margin: 36px 0 10px; font-size: 18px }
        button { padding: 9px 20px; border: 0; border-radius: 4px; background: var(--sail); color: #fff; font: inherit; font-weight: 600; cursor: pointer }
        button:focus-visible, input:focus-visible { outline: 2px solid var(--light); outline-offset: 2px }
        header button { background: none; color: var(--text); border: 1px solid var(--line) }
        .meters { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 28px }
        .meter b { display: block; font-size: 38px; line-height: 1.2; font-weight: 600 }
        .meter span { color: var(--muted) }
        progress { display: block; width: 100%; height: 6px; margin: 10px 0 6px; border: 0; border-radius: 3px; overflow: hidden; background: var(--line); accent-color: var(--light) }
        progress::-webkit-progress-bar { background: var(--line) }
        progress::-webkit-progress-value { background: var(--light) }
        progress::-moz-progress-bar { background: var(--light) }
        dl { display: grid; grid-template-columns: max-content 1fr; gap: 6px 24px; margin: 34px 0 0 }
        dt { color: var(--muted) }
        dd { margin: 0; overflow-wrap: anywhere }
        ul { margin: 0; padding: 0; list-style: none }
        li { padding: 7px 0; border-bottom: 1px solid var(--line); overflow-wrap: anywhere }
        .services { columns: 2 240px; column-gap: 40px }
        .services li { display: flex; justify-content: space-between; break-inside: avoid }
        .off { color: var(--muted) }
        form.login { display: grid; gap: 14px; max-width: 340px; margin: 9vh auto }
        form.login label { display: grid; gap: 4px; color: var(--muted) }
        input { padding: 10px 12px; border: 1px solid var(--line); border-radius: 4px; background: var(--water); color: var(--text); font: inherit }
        .bad { color: var(--bad); margin: 0 }
        """;

    /// <summary>Asks again every few seconds. A page nobody looks at asks nothing.</summary>
    public const string Script = """
        const state = document.getElementById('state'), lost = document.getElementById('lost');
        setInterval(async () => {
          if (document.hidden) return;
          try {
            const answer = await fetch('/status', { cache: 'no-store' });
            if (answer.status === 401) { location.reload(); return; }
            if (!answer.ok) throw new Error(answer.status);
            state.innerHTML = await answer.text();
            lost.hidden = true;
          } catch { lost.hidden = false; }
        }, 5000);
        """;

    public const string Picture = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="#c084fc" stroke-width="1.6" stroke-linejoin="round" stroke-linecap="round"><path d="M11 3v14H4C8 13 10 8 11 3zM13 6c3 3 5 7 6 11h-6zM3 20h18"/></svg>
        """;

    public static string CreateLogin(StatusTexts texts, bool isRefused) => Wrap(texts, "", $"""
        <main><form class="login" method="post" action="/login">
        {(isRefused ? $"<p class=\"bad\" role=\"alert\">{Escape(texts.Refused)}</p>" : "")}
        <label>{Escape(texts.Name)}<input name="name" autocomplete="username" autocapitalize="none" required autofocus></label>
        <label>{Escape(texts.Password)}<input name="password" type="password" autocomplete="current-password" required></label>
        <button>{Escape(texts.LogIn)}</button></form></main>
        """);

    public static string Create(StatusTexts texts, StatusState state) => Wrap(
        texts,
        $"<span>{Escape(state.UserName)}</span><form method=\"post\" action=\"/logout\"><button>{Escape(texts.LogOut)}</button></form>",
        $"<main><p id=\"lost\" class=\"bad\" role=\"status\" hidden>{Escape(texts.Lost)}</p><div id=\"state\">{CreateState(texts, state)}</div></main><script src=\"/status.js\"></script>");

    /// <summary>The part of the page that changes.</summary>
    public static string CreateState(StatusTexts texts, StatusState state)
    {
        var html = new StringBuilder("<div class=\"meters\">");
        foreach (StatusMeter meter in state.Meters)
        {
            html.Append(CultureInfo.InvariantCulture, $"<div class=\"meter\"><span>{Escape(meter.Name)}</span><b>{meter.Percent} %</b><progress max=\"100\" value=\"{meter.Percent}\"></progress>");
            html.Append(meter.Text == $"{meter.Percent} %" ? "" : $"<span>{Escape(meter.Text)}</span>").Append("</div>");
        }

        html.Append("</div><dl>");
        foreach ((string name, string value) in state.Facts)
        {
            html.Append(CultureInfo.InvariantCulture, $"<dt>{Escape(name)}</dt><dd>{Escape(value)}</dd>");
        }

        html.Append(CultureInfo.InvariantCulture, $"</dl><h2>{Escape(texts.Services)}</h2><ul class=\"services\">");
        foreach ((string name, bool isRunning) in state.Services)
        {
            html.Append(CultureInfo.InvariantCulture, $"<li{(isRunning ? "" : " class=\"off\"")}><span>{Escape(name)}</span><span>{Escape(isRunning ? texts.Running : texts.Stopped)}</span></li>");
        }

        html.Append("</ul>");
        AddList(texts.Connections, state.Connections);
        AddList(texts.Events, state.Events);
        return html.ToString();

        void AddList(string title, IReadOnlyList<string> lines)
        {
            if (lines.Count > 0)
            {
                html.Append(CultureInfo.InvariantCulture, $"<h2>{Escape(title)}</h2><ul>").AppendJoin("", lines.Select(static line => $"<li>{Escape(line)}</li>")).Append("</ul>");
            }
        }
    }

    /// <summary>Names and events may come from strangers. They must stay text.</summary>
    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);

    private static string Wrap(StatusTexts texts, string corner, string content) => $"""
        <!DOCTYPE html>
        <html lang="{texts.Language}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{ProductInfo.Name}</title><link rel="icon" href="/sail.svg"><link rel="stylesheet" href="/style.css"></head>
        <body><header><img src="/sail.svg" alt=""><h1>{ProductInfo.Name}</h1>{corner}</header>{content}</body></html>
        """;
}
