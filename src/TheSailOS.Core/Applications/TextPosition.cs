namespace TheSailOS.Core.Applications;

/// <summary>A place between two characters of a text.</summary>
/// <param name="Row">The line, from 0.</param>
/// <param name="Column">How many characters of the line are before it.</param>
public readonly record struct TextPosition(int Row, int Column) : IComparable<TextPosition>
{
    public int CompareTo(TextPosition other) => Row != other.Row ? Row.CompareTo(other.Row) : Column.CompareTo(other.Column);

    public static bool operator <(TextPosition left, TextPosition right) => left.CompareTo(right) < 0;

    public static bool operator >(TextPosition left, TextPosition right) => left.CompareTo(right) > 0;

    public static bool operator <=(TextPosition left, TextPosition right) => left.CompareTo(right) <= 0;

    public static bool operator >=(TextPosition left, TextPosition right) => left.CompareTo(right) >= 0;
}
