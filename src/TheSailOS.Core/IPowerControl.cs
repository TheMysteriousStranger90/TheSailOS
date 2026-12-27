namespace TheSailOS.Core;

/// <summary>Turns the machine off. Both leave the volume complete and do not return if they succeed.</summary>
public interface IPowerControl
{
    void Shutdown();

    void Restart();
}
