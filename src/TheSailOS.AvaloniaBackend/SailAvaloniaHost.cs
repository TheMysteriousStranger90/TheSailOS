using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Embedding;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Platform;
using Avalonia.Rendering;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.AvaloniaBackend.Rendering;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend;

/// <summary>
/// Runs one Avalonia application on a bare display. Create it once per process: Avalonia keeps its
/// services in static state.
/// </summary>
public sealed class SailAvaloniaHost
{
    private const string InterFamily = "fonts:Inter#Inter";
    private const string OwnFonts = "fonts:Sail";

    private readonly EventLoop _loop;
    private readonly FrameSurface _surface;
    private readonly IFrameSink _sink;
    private readonly EmbeddableControlRoot _root;
    private readonly TopLevelImpl _topLevel;
    private long _lastFrame;

    private SailAvaloniaHost(EventLoop loop, FrameSurface surface, IFrameSink sink, EmbeddableControlRoot root, TopLevelImpl topLevel, InputRouter input)
    {
        _loop = loop;
        _surface = surface;
        _sink = sink;
        _root = root;
        _topLevel = topLevel;
        Input = input;
        _surface.FrameDrawn += Present;
        _topLevel.CursorChanged += () => PointerShapeChanged?.Invoke();
        _topLevel.Clipboard.Changed += () => ClipboardChanged?.Invoke();
    }

    /// <summary>Raised when <see cref="PointerShape"/> has another shape.</summary>
    public event Action? PointerShapeChanged;

    /// <summary>Raised when something was copied.</summary>
    public event Action? ClipboardChanged;

    /// <summary>Raised with each frame, after it went to the display, and the parts that have changed.</summary>
    public event Action<PixelBuffer, IReadOnlyList<PixelRect>>? FrameShown;

    /// <summary>The smallest and the largest <see cref="Scaling"/>.</summary>
    public static (double Minimum, double Maximum) ScalingRange => (1, 2);

    /// <summary>The size of everything on the screen: 1.5 is 150 %.</summary>
    public double Scaling
    {
        get => _topLevel.RenderScaling;
        set
        {
            double scaling = Math.Clamp(value, ScalingRange.Minimum, ScalingRange.Maximum);
            if (scaling != Scaling)
            {
                _topLevel.SetScaling(scaling);
                PointerShapeChanged?.Invoke();
            }
        }
    }

    /// <summary>The size of the mouse pointer in addition to <see cref="Scaling"/>.</summary>
    public double PointerScaling
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                PointerShapeChanged?.Invoke();
            }
        }
    } = 1;

    /// <summary>What the mouse pointer looks like at its current place.</summary>
    public PointerShape PointerShape => PointerShapes.Get(_topLevel.Cursor, Scaling * PointerScaling);

    /// <summary>The kind of <see cref="PointerShape"/>, for somebody who draws the pointer themselves.</summary>
    public StandardCursorType PointerType => (_topLevel.Cursor as CursorImpl)?.Type ?? StandardCursorType.Arrow;

    public InputRouter Input { get; }

    public FrameStatistics Frames { get; } = new();

    /// <summary>The last finished frame. The display needs it to repair what the mouse pointer covered.</summary>
    public PixelBuffer Frame => _surface.Buffer;

    /// <summary>Starts <typeparamref name="TApp"/> and shows the view from <paramref name="createView"/>.</summary>
    /// <param name="sink">The display.</param>
    /// <param name="createView">Called when Avalonia is ready.</param>
    /// <param name="font">The font of all texts. Characters it does not have come from Inter.</param>
    public static SailAvaloniaHost Start<TApp>(IFrameSink sink, Func<Control> createView, EmbeddedFont? font = null)
        where TApp : Application, new()
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(createView);

        var loop = new EventLoop();
        var keyboard = new KeyboardDevice();
        var services = new PlatformServices();
        Compositor? compositor = null;

        // Far apart changes are drawn one by one instead of everything between them.
        AppBuilder.Configure<TApp>()
            .With(new CompositionOptions { UseRegionDirtyRectClipping = true })
            .UseStandardRuntimePlatformSubsystem()
            .UseRenderingSubsystem(static () => AvaloniaLocator.CurrentMutable
                .Bind<IPlatformRenderInterface>().ToConstant(new RenderInterface())
                .Bind<IFontManagerImpl>().ToConstant(new FontManagerImpl()), "Sail")
            .UseTextShapingSubsystem(static () => AvaloniaLocator.CurrentMutable
                .Bind<ITextShaperImpl>().ToConstant(new TextShaper()), "Sail")
            .UseWindowingSubsystem(() =>
            {
                Dispatcher.InitializeUIThreadDispatcher(loop);
                AvaloniaLocator.CurrentMutable
                    .Bind<IRenderLoop>().ToConstant(RenderLoop.FromTimer(loop))
                    .Bind<ICursorFactory>().ToConstant(services)
                    .Bind<IPlatformIconLoader>().ToConstant(services)
                    .Bind<IKeyboardDevice>().ToConstant(keyboard)
                    .Bind<IPlatformSettings>().ToConstant(new DefaultPlatformSettings())
                    .Bind<PlatformHotkeyConfiguration>().ToConstant(new PlatformHotkeyConfiguration(KeyModifiers.Control))
                    .Bind<KeyGestureFormatInfo>().ToConstant(new KeyGestureFormatInfo(new Dictionary<Key, string>(), meta: "Super"));
                compositor = new Compositor(null);
            }, "Sail")
            .With(new FontManagerOptions
            {
                DefaultFamilyName = font is null ? InterFamily : $"{OwnFonts}#{font.Family}",
                FontFallbacks = [new FontFallback { FontFamily = new FontFamily(InterFamily) }],
            })
            .WithInterFont()
            .ConfigureFonts(manager =>
            {
                if (font is not null)
                {
                    manager.AddFontCollection(new EmbeddedFontCollection(new Uri(OwnFonts), font.Folder));
                }
            })
            .SetupWithoutStarting();

        var surface = new FrameSurface(new PixelBuffer(sink.Width, sink.Height));

        // For the first fading of the whole screen. Later the kernel may not have so much memory in one piece.
        BufferPool.Return(new PixelBuffer(sink.Width, sink.Height));
        var topLevel = new TopLevelImpl(compositor!, surface);
        var root = new EmbeddableControlRoot(topLevel);
        var host = new SailAvaloniaHost(loop, surface, sink, root, topLevel, new InputRouter(topLevel, keyboard, new MouseDevice()));

        host.Input.Settle = () =>
        {
            root.UpdateLayout();
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
        };
        host.Input.Draw = loop.DrawFrame;
        root.Content = createView();
        root.Prepare();
        root.StartRendering();
        return host;
    }

    /// <summary>Takes over the size of the display after it was changed. Call it on the UI thread, not while a frame is drawn.</summary>
    public void FollowDisplay()
    {
        if (_sink.Width == Frame.Width && _sink.Height == Frame.Height)
        {
            return;
        }

        // The old buffers first: together with the new ones they may not fit into the memory.
        BufferPool.Clear();
        _surface.Buffer = new PixelBuffer(_sink.Width, _sink.Height);
        BufferPool.Return(new PixelBuffer(_sink.Width, _sink.Height));
        _topLevel.NotifyResized();
        _root.InvalidateVisual();
    }

    /// <summary>Lets go of what is only kept to be faster. After an <see cref="OutOfMemoryException"/> <see cref="Run"/> can go on then.</summary>
    public static void FreeMemory()
    {
        BufferPool.Clear();
        GC.Collect();
    }

    /// <summary>Replaces what is on the screen.</summary>
    public void Show(Control view) => _root.Content = view;

    /// <summary>Writes what was drawn last as a PNG file. The mouse pointer is not in it.</summary>
    public void SaveFrame(Stream target)
    {
        ArgumentNullException.ThrowIfNull(target);
        PngEncoder.Encode(Frame, target);
    }

    /// <summary>The text in the clipboard, or <see langword="null"/> if there is something else.</summary>
    public Task<string?> GetClipboardTextAsync() => _topLevel.Clipboard.TryGetTextAsync();

    public Task SetClipboardTextAsync(string text) => _topLevel.Clipboard.SetTextAsync(text);

    /// <summary>Handles events until <paramref name="token"/> is cancelled. Can be called again afterwards.</summary>
    /// <param name="pollInput">Called once per turn to feed <see cref="Input"/>.</param>
    /// <param name="idle">Waits a moment when there is nothing to do.</param>
    /// <param name="token">Ends the loop.</param>
    public void Run(Action pollInput, Action idle, CancellationToken token)
    {
        _loop.PollInput = pollInput;
        _loop.Idle = idle;
        _root.InvalidateVisual();
        Dispatcher.UIThread.MainLoop(token);
    }

    /// <summary>The root of everything on the screen, popups included. For tests.</summary>
    internal Control View => _root;

    /// <summary>Runs until nothing has happened for a moment, or for at most <paramref name="milliseconds"/>. For tests.</summary>
    internal void RunUntilIdle(int milliseconds = 1000)
    {
        // A change is on the screen after two turns of the render timer at most, 16 ms each.
        const long Quiet = 40;

        long start = _loop.Now;
        while (_loop.Now - Math.Max(start, Math.Max(_loop.LastWork, _lastFrame)) < Quiet && _loop.Now - start < milliseconds)
        {
            if (!_loop.RunOnce())
            {
                Thread.Sleep(1);
            }
        }
    }

    private void Present(IReadOnlyList<PixelRect> changed)
    {
        long start = Stopwatch.GetTimestamp();
        _sink.Present(_surface.Buffer, changed);
        _lastFrame = _loop.Now;
        FrameShown?.Invoke(_surface.Buffer, changed);
        Frames.Add(_surface.DrawingTime + Stopwatch.GetElapsedTime(start));
    }
}
