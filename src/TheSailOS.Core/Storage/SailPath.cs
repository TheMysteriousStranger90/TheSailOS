namespace TheSailOS.Core.Storage;

/// <summary>
/// An absolute, normalized path inside the system volume, such as <c>/Home/anna/notes.txt</c>. It cannot
/// contain <c>.</c> or <c>..</c>, so it cannot lead out of the volume.
/// </summary>
public sealed record SailPath
{
    private const int MaxNameLength = 255;
    private const string ForbiddenCharacters = "\\:*?\"<>|";

    private SailPath(string value) => Value = value;

    public static SailPath Root { get; } = new("/");

    public string Value { get; }

    public bool IsRoot => Value.Length == 1;

    /// <summary>The last part of the path; empty for the root.</summary>
    public string Name => Value[(Value.LastIndexOf('/') + 1)..];

    /// <summary>The containing directory. The root is its own parent.</summary>
    public SailPath Parent
    {
        get
        {
            int separator = Value.LastIndexOf('/');
            return separator <= 0 ? Root : new SailPath(Value[..separator]);
        }
    }

    public IReadOnlyList<string> Segments => IsRoot ? [] : Value[1..].Split('/');

    /// <summary>Interprets what a user typed: absolute, or relative to <paramref name="current"/>.</summary>
    /// <exception cref="ArgumentException">A name in the path is not allowed.</exception>
    public static SailPath Parse(string text, SailPath? current = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        List<string> segments = text[0] == '/' || current is null ? [] : [.. current.Segments];
        foreach (string part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part)
            {
                case ".":
                    break;
                case "..":
                    if (segments.Count > 0)
                    {
                        segments.RemoveAt(segments.Count - 1);
                    }

                    break;
                default:
                    ValidateName(part);
                    segments.Add(part);
                    break;
            }
        }

        return segments.Count == 0 ? Root : new SailPath("/" + string.Join('/', segments));
    }

    public SailPath Combine(string name)
    {
        ValidateName(name);
        return new SailPath(IsRoot ? "/" + name : $"{Value}/{name}");
    }

    /// <summary>Whether this is <paramref name="directory"/> or something inside it.</summary>
    public bool IsWithin(SailPath directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        return directory.IsRoot
            || Value.Equals(directory.Value, StringComparison.OrdinalIgnoreCase)
            || Value.StartsWith(directory.Value + "/", StringComparison.OrdinalIgnoreCase);
    }

    public override string ToString() => Value;

    /// <summary>Whether something may be called like this.</summary>
    internal static bool IsValidName(string name)
    {
        try
        {
            ValidateName(name);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (name is "." or ".." || name.Length > MaxNameLength || name.Contains('/', StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{name}' is not a valid name.");
        }

        foreach (char character in name)
        {
            if (char.IsControl(character) || ForbiddenCharacters.Contains(character, StringComparison.Ordinal))
            {
                throw new ArgumentException($"A name cannot contain any of {ForbiddenCharacters} or control characters.");
            }
        }

        // FAT drops them silently, so "secret." would open "secret" under another name.
        if (name[^1] is '.' or ' ')
        {
            throw new ArgumentException("A name cannot end with a dot or a space.");
        }
    }
}
