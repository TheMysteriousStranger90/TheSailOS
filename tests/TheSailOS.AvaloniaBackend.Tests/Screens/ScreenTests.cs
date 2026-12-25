using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.Desktop;

namespace TheSailOS.AvaloniaBackend.Tests.Screens;

/// <summary>
/// Runs the real views with the real backend, exactly as the kernel does. Avalonia can be started once per
/// process and only on one thread, so this is one test that walks through the screens.
/// </summary>
public sealed class ScreenTests
{
    private readonly MemorySink _sink = new(1280, 800);
    private SailAvaloniaHost? _host;
    private Control? _view;

    private SailAvaloniaHost Host => _host ?? throw new InvalidOperationException("The host was not started.");

    [Fact]
    public void Screens_UsedWithMouseAndKeyboard_ReactAndRedraw()
    {
        var prototype = new PrototypeViewModel();
        _host = SailAvaloniaHost.Start<App>(_sink, () => _view = PrototypeScreen.Create(prototype));
        Host.RunUntilIdle();

        WalkThroughPrototype(prototype);
        WalkThroughGallery();
    }

    private void WalkThroughPrototype(PrototypeViewModel viewModel)
    {
        Assert.True(_sink.FrameCount > 0, "The first frame was not drawn.");
        SaveScreen("prototype-start");
        AssertHasText(Host.Frame, BoundsOf("Greeting"));

        Click("CounterButton");
        Click("CounterButton");
        Assert.Equal(2, viewModel.Clicks);
        AssertScreenIsUpToDate();

        Click("NameBox");
        Host.Input.PressKey(Key.B, KeyModifiers.Shift, "Б");
        Host.Input.PressKey(Key.O, text: "o");
        Host.Input.PressKey(Key.X, text: "x");
        Host.Input.PressKey(Key.Back, text: "\b");
        Host.RunUntilIdle();
        Assert.Equal("Бo", viewModel.Name);
        Assert.All(_sink.LastChange, rect => Assert.True(rect.Height < 100, $"Typing a letter redrew {rect}."));
        AssertScreenIsUpToDate();

        int background = Host.Frame.Row(5)[5];
        Click("ThemeSwitch");
        Assert.False(viewModel.IsDark);
        Assert.NotEqual(background, Host.Frame.Row(5)[5]);

        bool left = false;
        viewModel.ExitRequested += (_, _) => left = true;
        Click("ExitButton");
        Assert.True(left);
        SaveScreen("prototype-end");
        viewModel.IsDark = true;
    }

    private void WalkThroughGallery()
    {
        var viewModel = new GalleryViewModel();
        viewModel.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(GalleryViewModel.ScalePercent))
            {
                Host.Scaling = viewModel.ScalePercent / 100.0;
            }
        };
        _view = new GalleryView { DataContext = viewModel };
        Host.Show(_view);
        Host.RunUntilIdle();
        SaveScreen("gallery");

        // Popups are part of the only window.
        Click("PortBox");
        SaveScreen("gallery-list");
        Host.Input.PressKey(Key.Down);
        Host.Input.PressKey(Key.Enter);
        Host.RunUntilIdle();
        Assert.Equal("Venezia", viewModel.SelectedPort);

        Click("MenuButton");
        SaveScreen("gallery-menu");
        Host.Input.PressKey(Key.Enter);
        Host.RunUntilIdle();
        Assert.Equal("raise", viewModel.LastChoice);

        PixelRect area = MoveTo("ContextArea");
        Host.Input.SetRightButton(true);
        Host.Input.SetRightButton(false);
        Host.RunUntilIdle();
        SaveScreen("gallery-context");
        Host.Input.MovePointer(area.Center.X + 30, area.Center.Y + 24);
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);

        // The next click may come before the menu has gone. It must not be lost.
        PixelRect box = BoundsOf("SourceBox");
        Host.Input.MovePointer(box.Center.X, box.Center.Y);
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);
        Host.RunUntilIdle();
        Host.Input.PressKey(Key.A, text: "x");
        Host.RunUntilIdle();
        Assert.Equal("context", viewModel.LastChoice);
        Assert.Equal("x", viewModel.Source);
        viewModel.Source = null;

        MoveTo("ContextArea");
        Thread.Sleep(500);
        Host.RunUntilIdle();
        SaveScreen("gallery-tooltip");

        // The clipboard.
        Click("SourceBox");
        Host.Input.PressKey(Key.A, text: "ж");
        Host.Input.PressKey(Key.B, text: "é");
        Host.Input.PressKey(Key.A, KeyModifiers.Control, "a");
        Host.Input.PressKey(Key.C, KeyModifiers.Control, "c");
        Click("TargetBox");
        Host.Input.PressKey(Key.V, KeyModifiers.Control, "v");
        Host.Input.PressKey(Key.V, KeyModifiers.Control, "v");
        Host.RunUntilIdle();
        Assert.Equal("жéжé", viewModel.Target);

        // Pointers.
        PointerShape text = Host.PointerShape;
        MoveTo("HandArea");
        Assert.NotSame(text, Host.PointerShape);
        PointerShape hand = Host.PointerShape;
        Assert.InRange(hand.HotSpotX, 1, hand.Image.Width - 1);

        // Two animated places far apart must not redraw everything between them.
        Click("AnimationSwitch");
        MoveTo("SourceBox");
        long pixels = _sink.LastChange.Sum(rect => (long)rect.Width * rect.Height);
        Assert.InRange(pixels, 1, 100_000);
        Click("AnimationSwitch");

        // The scale. The pointer hits the same controls, which are elsewhere now.
        Click("LargerButton");
        Click("LargerButton");
        Assert.Equal(150, viewModel.ScalePercent);
        AssertScreenIsUpToDate();
        SaveScreen("gallery-150");
        Click("LargerButton");
        Click("LargerButton");
        Assert.Equal(2, Host.Scaling);
        SaveScreen("gallery-200");
        for (int i = 0; i < 4; i++)
        {
            Click("SmallerButton");
        }

        Assert.Equal(1, Host.Scaling);
        AssertScreenIsUpToDate();
        SaveScreen("gallery-end");
    }

    private void Click(string name)
    {
        MoveTo(name);
        Host.Input.SetLeftButton(true);
        Host.RunUntilIdle();
        Host.Input.SetLeftButton(false);
        Host.RunUntilIdle();
    }

    private PixelRect MoveTo(string name)
    {
        PixelRect bounds = BoundsOf(name);
        Host.Input.MovePointer(bounds.Center.X, bounds.Center.Y);
        Host.RunUntilIdle();
        return bounds;
    }

    private PixelRect BoundsOf(string name)
    {
        Control control = _view!.FindControl<Control>(name)!;
        Matrix toWindow = control.TransformToVisual(TopLevel.GetTopLevel(control)!)!.Value;
        return PixelRect.FromRect(new Rect(control.Bounds.Size).TransformToAABB(toWindow), Host.Scaling);
    }

    /// <summary>The backend must report everything it has drawn, otherwise old pixels stay on the screen.</summary>
    private void AssertScreenIsUpToDate() => Assert.True(Host.Frame.Pixels.AsSpan().SequenceEqual(_sink.Shown.Pixels), "The screen shows old pixels.");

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
    private void SaveScreen(string name)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "screens");
        Directory.CreateDirectory(directory);
        using FileStream file = File.Create(Path.Combine(directory, name + ".png"));
        PngEncoder.Encode(Host.Frame, file);
    }
}
