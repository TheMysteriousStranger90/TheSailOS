namespace TheSailOS.Core.Lua;

/// <summary>A script was ended from outside. It cannot catch that.</summary>
public sealed class LuaStoppedException : Exception
{
    public LuaStoppedException()
    {
    }

    public LuaStoppedException(string message)
        : base(message)
    {
    }

    public LuaStoppedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
