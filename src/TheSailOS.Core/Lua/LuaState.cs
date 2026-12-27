using System.Globalization;
using Cosmos.Executable.Lua;

namespace TheSailOS.Core.Lua;

/// <summary>Takes values out of Lua and puts them in. A text of Lua is a row of bytes; here it is text as everywhere else.</summary>
internal static class LuaState
{
    public static string GetText(this ILuaState state, int index) => LuaText.Decode(state.L_CheckString(index));

    public static string? GetTextOrNull(this ILuaState state, int index) => state.IsNoneOrNil(index) ? null : state.GetText(index);

    public static void PushText(this ILuaState state, string? text)
    {
        if (text is null)
        {
            state.PushNil();
        }
        else
        {
            state.PushString(LuaText.Encode(text));
        }
    }

    /// <summary>Bytes as they are, without looking for letters in them.</summary>
    public static void PushBytes(this ILuaState state, ReadOnlySpan<byte> bytes) =>
        state.PushString(string.Create(bytes.Length, bytes, static (target, source) =>
        {
            for (int i = 0; i < target.Length; i++)
            {
                target[i] = (char)source[i];
            }
        }));

    public static byte[] GetBytes(string text) => [.. text.Select(static letter => (byte)letter)];

    /// <summary>A named value of a table, or <see langword="null"/>.</summary>
    public static string? GetFieldText(this ILuaState state, int table, string name)
    {
        state.GetField(table, name);
        string? result = state.Type(-1) switch
        {
            LuaType.LUA_TSTRING => LuaText.Decode(state.ToString(-1)),
            LuaType.LUA_TNUMBER => state.IsInteger(-1) ? state.ToInteger(-1).ToString(CultureInfo.InvariantCulture) : state.ToNumber(-1).ToString(CultureInfo.InvariantCulture),
            LuaType.LUA_TBOOLEAN => state.ToBoolean(-1) ? "true" : "false",
            _ => null,
        };
        state.Pop(1);
        return result;
    }
}
