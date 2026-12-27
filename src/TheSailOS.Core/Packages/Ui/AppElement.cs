namespace TheSailOS.Core.Packages.Ui;

/// <summary>A part of the window of a package, as it is at one moment. The desktop shows it and never changes it.</summary>
/// <param name="Id">Its number. The same part keeps it.</param>
/// <param name="Kind">What it is.</param>
public sealed record AppElement(int Id, AppElementKind Kind)
{
    public string Text { get; init; } = "";

    /// <summary>What stands in a field before somebody types.</summary>
    public string Hint { get; init; } = "";

    /// <summary>What was typed, or how far something is, from 0 to 1.</summary>
    public string Value { get; init; } = "";

    /// <summary>Rises when the package changes <see cref="Value"/>, <see cref="IsChecked"/> or <see cref="Index"/>, so that nothing is lost that somebody types meanwhile.</summary>
    public int Stamp { get; init; }

    public bool IsChecked { get; init; }

    public IReadOnlyList<string> Options { get; init; } = [];

    /// <summary>What is chosen from <see cref="Options"/>, or -1.</summary>
    public int Index { get; init; } = -1;

    public bool IsEnabled { get; init; } = true;

    public bool IsVisible { get; init; } = true;

    /// <summary>The size of the letters, or 0 for the usual one.</summary>
    public double Size { get; init; }

    public bool IsBold { get; init; }

    /// <summary>A name of the theme such as <c>accent</c>, or <c>#RRGGBB</c>; empty for the usual one.</summary>
    public string Color { get; init; } = "";

    /// <summary><c>left</c>, <c>center</c> or <c>right</c>.</summary>
    public string Align { get; init; } = "";

    /// <summary>In pixels, or 0 for as much as it needs.</summary>
    public double Width { get; init; }

    /// <summary>In pixels, or 0 for as much as it needs.</summary>
    public double Height { get; init; }

    /// <summary>Whether it takes the room that is left.</summary>
    public bool IsGrowing { get; init; }

    /// <summary>The room between the children.</summary>
    public double Gap { get; init; }

    /// <summary>The room around the children.</summary>
    public double Padding { get; init; }

    /// <summary>How many lines a field has.</summary>
    public int Lines { get; init; } = 1;

    /// <summary>Whether its children can be moved if there is not enough room.</summary>
    public bool CanScroll { get; init; }

    /// <summary>Whether the package wants to hear of keys, or of the mouse on a canvas.</summary>
    public IReadOnlySet<string> Events { get; init; } = new HashSet<string>();

    /// <summary>What is drawn on a canvas.</summary>
    public IReadOnlyList<AppShape> Shapes { get; init; } = [];

    public IReadOnlyList<AppElement> Children { get; init; } = [];
}
