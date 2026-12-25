namespace TheSailOS.Core.Processes;

public enum ProcessKind
{
    /// <summary>Belongs to the system and runs all the time.</summary>
    Service,

    /// <summary>The dialogue on a console.</summary>
    Shell,

    /// <summary>Started by a user with <c>&amp;</c>.</summary>
    Job,

    /// <summary>Started by the scheduler.</summary>
    Task,
}
