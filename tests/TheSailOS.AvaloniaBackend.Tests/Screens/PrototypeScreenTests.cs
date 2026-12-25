using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.Desktop;

namespace TheSailOS.AvaloniaBackend.Tests.Screens;

/// <summary>
/// Runs the real view with the real backend, exactly as the kernel does. Avalonia can be started once per
/// process and only on one thread, so this is one test that walks through the screen.
/// </summary>
public sealed class PrototypeScreenTests
{
    [Fact]
    public void Screen_UsedWithMouseAndKeyboard_ReactsAndRedraws()
    {
        var sink = new MemorySink(1280, 800);
        var viewModel = new PrototypeViewModel();
        Control? view = null;
        SailAvaloniaHost host = SailAvaloniaHost.Start<App>(sink, () => view = PrototypeScreen.Create(viewModel));
        host.RunUntilIdle();

        Assert.True(sink.FrameCount > 0, "The first frame was not drawn.");
        SaveBitmap(host.Frame, "prototype-start.bmp");
        AssertHasText(host.Frame, BoundsOf<TextBlock>("Greeting"));

        Click("CounterButton");
        Click("CounterButton");
        Assert.Equal(2, viewModel.Clicks);

        Click("NameBox");
        host.Input.PressKey(Key.B, KeyModifiers.Shift, "Б");
        host.Input.PressKey(Key.O, text: "o");
        host.Input.PressKey(Key.X, text: "x");
        host.Input.PressKey(Key.Back, text: "\b");
        host.RunUntilIdle();
        Assert.Equal("Бo", viewModel.Name);

        int background = host.Frame.Row(5)[5];
        Click("ThemeSwitch");
        Assert.False(viewModel.IsDark);
        Assert.NotEqual(background, host.Frame.Row(5)[5]);

        bool left = false;
        viewModel.ExitRequested += (_, _) => left = true;
        Click("ExitButton");
        Assert.True(left);
        SaveBitmap(host.Frame, "prototype-end.bmp");

        void Click(string name)
        {
            PixelRect bounds = BoundsOf<Control>(name);
            host.Input.MovePointer(bounds.Center.X, bounds.Center.Y);
            host.Input.SetLeftButton(true);
            host.RunUntilIdle();
            host.Input.SetLeftButton(false);
            host.RunUntilIdle();
        }

        PixelRect BoundsOf<T>(string name)
            where T : Control
        {
            T control = view!.FindControl<T>(name)!;
            Matrix toScreen = control.TransformToVisual(TopLevel.GetTopLevel(control)!)!.Value;
            return PixelRect.FromRect(new Rect(control.Bounds.Size).TransformToAABB(toScreen), 1);
        }
    }

    private static void AssertHasText(PixelBuffer frame, PixelRect area)
    {
        var colors = new HashSet<int>();
        for (int y = area.Y; y < area.Bottom; y++)
        {
            colors.UnionWith(frame.Row(y).Slice(area.X, area.Width).ToArray());
        }

        // The background, the text colour and the shades of the smoothed edges between them.
        Assert.True(colors.Count > 5, $"Only {colors.Count} colours where text should be.");
    }

    /// <summary>For a look at the result after the test run: bin/.../screens.</summary>
    private static void SaveBitmap(PixelBuffer frame, string name)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "screens");
        Directory.CreateDirectory(directory);
        using var writer = new BinaryWriter(File.Create(Path.Combine(directory, name)));
        int size = frame.Pixels.Length * sizeof(int);
        writer.Write((ushort)0x4D42);
        writer.Write(54 + size);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(frame.Width);
        writer.Write(-frame.Height);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(0);
        writer.Write(size);
        writer.Write(0L);
        writer.Write(0L);
        foreach (int pixel in frame.Pixels)
        {
            writer.Write(pixel);
        }
    }
}
