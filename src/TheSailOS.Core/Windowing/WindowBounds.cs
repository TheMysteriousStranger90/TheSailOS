namespace TheSailOS.Core.Windowing;

/// <summary>A place on the desktop in units of the view, which are pixels at a scale of 100 %.</summary>
public readonly record struct WindowBounds(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}
