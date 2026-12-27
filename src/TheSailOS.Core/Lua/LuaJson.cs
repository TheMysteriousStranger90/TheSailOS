using System.Globalization;
using System.Text;
using System.Text.Json;
using Cosmos.Executable.Lua;

namespace TheSailOS.Core.Lua;

/// <summary>JSON for scripts: <c>json.decode</c> and <c>json.encode</c>.</summary>
internal static class LuaJson
{
    private const int MaximumDepth = 60;

    public static void Decode(ILuaState state, string text)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = MaximumDepth });
            Push(state, document.RootElement);
        }
        catch (JsonException exception)
        {
            throw new LuaFailedException("This is no JSON: " + exception.Message, exception);
        }
    }

    public static string Encode(ILuaState state, int index, Action check)
    {
        var text = new StringBuilder();
        Write(state, state.AbsIndex(index), text, 0, check);
        return text.ToString();
    }

    private static void Push(ILuaState state, JsonElement element)
    {
        state.L_CheckStack(4, "too deep");
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                state.NewTable();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    state.PushText(property.Name);
                    Push(state, property.Value);
                    state.RawSet(-3);
                }

                break;
            case JsonValueKind.Array:
                state.CreateTable(element.GetArrayLength(), 0);
                int place = 0;
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Push(state, item);
                    state.RawSetI(-2, ++place);
                }

                break;
            case JsonValueKind.String:
                state.PushText(element.GetString());
                break;
            case JsonValueKind.Number when element.TryGetInt64(out long whole):
                state.PushInteger(whole);
                break;
            case JsonValueKind.Number:
                state.PushNumber(element.GetDouble());
                break;
            case JsonValueKind.True or JsonValueKind.False:
                state.PushBoolean(element.ValueKind == JsonValueKind.True);
                break;
            default:
                state.PushNil();
                break;
        }
    }

    private static void Write(ILuaState state, int index, StringBuilder text, int depth, Action check)
    {
        if (depth > MaximumDepth)
        {
            throw new LuaFailedException("The table is too deep for JSON. It may contain itself.");
        }

        state.L_CheckStack(4, "too deep");
        switch (state.Type(index))
        {
            case LuaType.LUA_TNIL:
                text.Append("null");
                break;
            case LuaType.LUA_TBOOLEAN:
                text.Append(state.ToBoolean(index) ? "true" : "false");
                break;
            case LuaType.LUA_TNUMBER when state.IsInteger(index):
                text.Append(state.ToInteger(index).ToString(CultureInfo.InvariantCulture));
                break;
            case LuaType.LUA_TNUMBER when double.IsFinite(state.ToNumber(index)):
                text.Append(state.ToNumber(index).ToString("R", CultureInfo.InvariantCulture));
                break;
            case LuaType.LUA_TSTRING:
                WriteText(LuaText.Decode(state.ToString(index)), text);
                break;
            case LuaType.LUA_TTABLE:
                WriteTable(state, index, text, depth, check);
                break;
            default:
                throw new LuaFailedException($"a {state.TypeName(state.Type(index))} cannot be written as JSON");
        }
    }

    private static void WriteTable(ILuaState state, int index, StringBuilder text, int depth, Action check)
    {
        int length = state.RawLen(index);
        bool isFirst = true;
        if (length > 0)
        {
            text.Append('[');
            for (int i = 1; i <= length; i++)
            {
                text.Append(isFirst ? "" : ",");
                isFirst = false;
                state.RawGetI(index, i);
                Write(state, state.GetTop(), text, depth + 1, check);
                state.Pop(1);
                if ((i & 1023) == 0)
                {
                    check();
                }
            }

            text.Append(']');
            return;
        }

        text.Append('{');
        state.PushNil();
        while (state.Next(index))
        {
            // Asking a number for its text would change the key, and then the walk loses its way.
            if (state.Type(-2) != LuaType.LUA_TSTRING)
            {
                throw new LuaFailedException("the keys of an object of JSON have to be texts");
            }

            text.Append(isFirst ? "" : ",");
            isFirst = false;
            WriteText(LuaText.Decode(state.ToString(-2)), text);
            text.Append(':');
            Write(state, state.GetTop(), text, depth + 1, check);
            state.Pop(1);
        }

        text.Append('}');
    }

    private static void WriteText(string value, StringBuilder text)
    {
        text.Append('"');
        foreach (char letter in value)
        {
            _ = letter switch
            {
                '"' => text.Append("\\\""),
                '\\' => text.Append("\\\\"),
                '\n' => text.Append("\\n"),
                < ' ' => text.Append("\\u").Append(((int)letter).ToString("x4", CultureInfo.InvariantCulture)),
                _ => text.Append(letter),
            };
        }

        text.Append('"');
    }
}
