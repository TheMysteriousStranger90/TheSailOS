using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Services;

/// <summary>A part of the system that works in the background.</summary>
public abstract class SystemService
{
    public abstract string Name { get; }

    public abstract string Description { get; }

    /// <summary>Whether it runs on a system where nobody has decided about it.</summary>
    public virtual bool StartsByDefault => true;

    /// <summary>Works until <paramref name="process"/> is asked to stop. It may be started again later.</summary>
    public abstract void Run(SailProcess process);
}
