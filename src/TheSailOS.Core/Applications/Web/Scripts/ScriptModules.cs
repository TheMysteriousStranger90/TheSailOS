using System.Text.Json;
using Jint;
using Jint.Runtime.Modules;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>Finds what scripts of the kind <c>module</c> import.</summary>
internal sealed class ScriptModules(PageRuntime runtime, ScriptLimits limits) : IModuleLoader
{
    private const string Inline = "inline:";

    private readonly Dictionary<string, (string Text, string Source)> _texts = [];
    private Dictionary<string, string>? _names;

    /// <summary>Keeps a script of the page.</summary>
    /// <returns>The name to import it with.</returns>
    public string Add(string text, string source)
    {
        string name = Inline + _texts.Count.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
        _texts[name] = (text, source);
        return name;
    }

    /// <summary>The address of a module, or of the page it stands in.</summary>
    public string FindSource(string? location) => location is null ? "" : _texts.TryGetValue(location, out var own) ? own.Source : location;

    public ResolvedSpecifier Resolve(string? referencingModuleLocation, ModuleRequest moduleRequest)
    {
        string name = moduleRequest.Specifier;
        if (_texts.ContainsKey(name))
        {
            return new ResolvedSpecifier(moduleRequest, name, null, SpecifierType.Bare);
        }

        _names ??= ReadNames();
        Uri page = runtime.Page.BaseAddress;
        if (_names.TryGetValue(name, out string? known))
        {
            name = known;
        }
        else if (!name.StartsWith('.') && !name.StartsWith('/') && !name.Contains("://", StringComparison.Ordinal))
        {
            throw new ModuleResolutionException("Nobody has said where this is", name, referencingModuleLocation, null);
        }
        else if (referencingModuleLocation is not null)
        {
            string source = _texts.TryGetValue(referencingModuleLocation, out var own) ? own.Source : referencingModuleLocation;
            page = Uri.TryCreate(source, UriKind.Absolute, out Uri? parsed) ? parsed : page;
        }

        return WebAddress.TryResolve(page, name, out Uri? address)
            ? new ResolvedSpecifier(moduleRequest, address.AbsoluteUri, address, SpecifierType.RelativeOrAbsolute)
            : throw new ModuleResolutionException("This is no address", name, referencingModuleLocation, null);
    }

    public Module LoadModule(Engine engine, ResolvedSpecifier resolved)
    {
        string key = resolved.Key;
        string? text;
        if (_texts.TryGetValue(key, out var own))
        {
            text = own.Text;
        }
        else
        {
            limits.Pause();
            text = runtime.LoadModule(key);
            limits.Resume();
        }

        return text is null
            ? throw new ModuleResolutionException("It cannot be loaded", key, null, null)
            : ModuleFactory.BuildSourceTextModule(engine, ScriptText.ReadModule(text, key));
    }

    /// <summary>A page may give names to addresses.</summary>
    private Dictionary<string, string> ReadNames()
    {
        var result = new Dictionary<string, string>();
        if (runtime.Page.Root.Descendants.FirstOrDefault(static node => node.Name == "script" && node["type"] == "importmap") is not { } map)
        {
            return result;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(map.InnerText);
            if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("imports", out JsonElement imports) && imports.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty entry in imports.EnumerateObject().Where(static entry => entry.Value.ValueKind == JsonValueKind.String))
                {
                    result[entry.Name] = entry.Value.GetString()!;
                }
            }
        }
        catch (JsonException)
        {
            // Then the names lead nowhere, and the script says which.
        }

        return result;
    }
}
