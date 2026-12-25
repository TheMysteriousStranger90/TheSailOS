using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Security;

/// <summary>What the owner, the group and everybody else may do. Written as <c>rwxr-x---</c> or <c>750</c>.</summary>
public readonly record struct PermissionSet(Access Owner, Access Group, Access Others)
{
    private const Access All = Access.Read | Access.Write | Access.Enter;

    /// <summary>The same rights for a file: files are not entered.</summary>
    public PermissionSet WithoutEnter() =>
        new(Owner & ~Access.Enter, Group & ~Access.Enter, Others & ~Access.Enter);

    /// <summary>Everybody who may read a script may also start it.</summary>
    public PermissionSet WithEnter() => new(AddEnter(Owner), AddEnter(Group), AddEnter(Others));

    public static bool TryParse(string? text, out PermissionSet permissions)
    {
        permissions = default;

        if (text is { Length: 3 } && text.All(digit => digit is >= '0' and <= '7'))
        {
            permissions = new PermissionSet((Access)(text[0] - '0'), (Access)(text[1] - '0'), (Access)(text[2] - '0'));
            return true;
        }

        if (text is not { Length: 9 }
            || !TryParseLetters(text.AsSpan(0, 3), out Access owner)
            || !TryParseLetters(text.AsSpan(3, 3), out Access group)
            || !TryParseLetters(text.AsSpan(6, 3), out Access others))
        {
            return false;
        }

        permissions = new PermissionSet(owner, group, others);
        return true;
    }

    public static PermissionSet Parse(string text) =>
        TryParse(text, out PermissionSet permissions)
            ? permissions
            : throw new FormatException($"'{text}' is not a permission set. Use for example 640 or rw-r-----.");

    public override string ToString() => Letters(Owner) + Letters(Group) + Letters(Others);

    [SuppressMessage("Style", "IDE0072", Justification = "Only the three letters are possible.")]
    private static bool TryParseLetters(ReadOnlySpan<char> text, out Access access)
    {
        access = Access.None;
        const string Expected = "rwx";
        for (int i = 0; i < Expected.Length; i++)
        {
            if (text[i] == Expected[i])
            {
                access |= (Access)(4 >> i);
            }
            else if (text[i] != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static string Letters(Access access) => (access & All) switch
    {
        var rights => string.Concat(
            rights.HasFlag(Access.Read) ? "r" : "-",
            rights.HasFlag(Access.Write) ? "w" : "-",
            rights.HasFlag(Access.Enter) ? "x" : "-"),
    };

    private static Access AddEnter(Access access) =>
        access.HasFlag(Access.Read) ? access | Access.Enter : access;
}
