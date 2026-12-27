namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>What a script wants to load.</summary>
internal sealed record ScriptQuestion(string Method, string Address, IReadOnlyList<KeyValuePair<string, string>> Headers, string? Body, bool HasCookies);
