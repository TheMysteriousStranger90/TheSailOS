using Jint;
using Jint.Native.Object;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// An element as the library in <c>Page.js</c> holds it. It keeps the object the scripts see (<c>node</c>), so both live as
/// long as somebody needs one of them.
/// </summary>
internal sealed class ScriptNode : ObjectInstance
{
    public ScriptNode(Engine engine, HtmlNode node)
        : base(engine) => Node = node;

    public HtmlNode Node { get; }
}
