namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>A script was ended, because it took too much time or memory or its page is gone.</summary>
public sealed class ScriptStoppedException : Exception
{
    public ScriptStoppedException()
    {
    }

    public ScriptStoppedException(string message)
        : base(message)
    {
    }

    public ScriptStoppedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
