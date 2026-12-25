namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Memory for one row, shared by everything a drawing context does.</summary>
internal sealed class RowScratch
{
    private byte[] _coverage = [];
    private byte[] _second = [];
    private byte[] _clipped = [];
    private uint[] _colors = [];

    public Span<byte> Coverage(int width) => Get(ref _coverage, width);

    public Span<byte> Second(int width) => Get(ref _second, width);

    public Span<byte> Clipped(int width) => Get(ref _clipped, width);

    public Span<uint> Colors(int width) => Get(ref _colors, width);

    private static Span<T> Get<T>(ref T[] array, int width)
    {
        if (array.Length < width)
        {
            array = new T[width];
        }

        return array.AsSpan(0, width);
    }
}
