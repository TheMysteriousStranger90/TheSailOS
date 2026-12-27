using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using TheSailOS.Core.Consoles;

namespace TheSailOS.Kernel;

/// <summary>The built-in font with Cyrillic letters, for text encoded by <see cref="ConsoleCodePage"/>.</summary>
internal sealed class ConsoleFont : Font
{
    private ConsoleFont(byte[] glyphs)
        : base(8, 16, glyphs)
    {
    }

    /// <summary>Clears the screen. Consoles created later use the font of the first one.</summary>
    public static void Install()
    {
        if (KernelConsole.Default is { } console && ConsoleCodePage.CreateFont(PCScreenFont.DefaultFont.Data) is { } glyphs)
        {
            console.Font = new ConsoleFont(glyphs);
        }
        else
        {
            SerialLog.WriteLine("console font unknown, no Cyrillic letters");
        }
    }
}
