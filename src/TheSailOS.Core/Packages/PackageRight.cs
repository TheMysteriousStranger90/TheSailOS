using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Packages;

/// <summary>One thing a package may do.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Target">Which directory, server or command; empty where there is no choice.</param>
public sealed record PackageRight(PermissionKind Kind, string Target)
{
    private const int MaximumTarget = 200;

    /// <summary>Understands <c>read ~/Documents</c>, <c>network example.com</c>, <c>notify</c>...</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out PackageRight? permission)
    {
        ArgumentNullException.ThrowIfNull(text);

        permission = null;
        string[] parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || !Enum.TryParse(parts[0], ignoreCase: true, out PermissionKind kind) || !Enum.IsDefined(kind) || char.IsAsciiDigit(parts[0][0]))
        {
            return false;
        }

        string target = parts.Length > 1 ? parts[1] : "";
        bool isRight = target.Length <= MaximumTarget && !target.Any(char.IsControl) && kind switch
        {
            PermissionKind.Read or PermissionKind.Write => target == "~" || target.StartsWith("~/", StringComparison.Ordinal) || target.StartsWith('/'),
            PermissionKind.Network => target == "*" || (target.Length > 0 && target.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-' or '*')),
            PermissionKind.Run => target.Length > 0 && target.All(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_'),
            _ => target.Length == 0,
        };
        permission = isRight ? new PackageRight(kind, target) : null;
        return isRight;
    }

#pragma warning disable CA1308 // It is written in small letters.
    public override string ToString() => $"{Kind.ToString().ToLowerInvariant()} {Target}".TrimEnd();
#pragma warning restore CA1308
}
