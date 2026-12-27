using Jint.Native;
using Jint.Runtime.Modules;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>Tells a module where it comes from (<c>import.meta.url</c>). Many load their other parts from there.</summary>
internal sealed class ScriptWorld(ScriptModules modules) : Jint.Runtime.Host
{
    private static readonly JsValue s_url = new JsString("url");

    public override List<KeyValuePair<JsValue, JsValue>> GetImportMetaProperties(Module moduleRecord)
    {
        ArgumentNullException.ThrowIfNull(moduleRecord);
        return [KeyValuePair.Create<JsValue, JsValue>(s_url, new JsString(modules.FindSource(moduleRecord.Location)))];
    }
}
