using Jint.Native;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>Something a script wants to do later.</summary>
internal sealed class ScriptTimer(int id, JsValue action, long due, int interval)
{
    public int Id => id;

    public JsValue Action => action;

    /// <summary>In milliseconds, as <see cref="Environment.TickCount64"/>.</summary>
    public long Due { get; set; } = due;

    /// <summary>After how long again, or 0 for only once.</summary>
    public int Interval => interval;
}
