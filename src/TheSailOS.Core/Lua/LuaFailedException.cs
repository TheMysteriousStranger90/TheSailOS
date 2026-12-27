namespace TheSailOS.Core.Lua;

/// <summary>An error of a script that nobody has caught there. The message says in which line.</summary>
public sealed class LuaFailedException : Exception
{
    public LuaFailedException()
    {
    }

    public LuaFailedException(string message)
        : base(message)
    {
    }

    public LuaFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
