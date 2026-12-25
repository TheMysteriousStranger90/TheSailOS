using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Embedding;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using TheSailOS.AvaloniaBackend.Drawing;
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
    private readonly EventLoop _loop;
    private readonly FrameSurface _surface;
    private readonly IFrameSink _sink;
    private readonly EmbeddableControlRoot _root;

    private SailAvaloniaHost(EventLoop loop, FrameSurface surface, IFrameSink sink, EmbeddableControlRoot root, InputRouter input)
    {
        _loop = loop;
        _surface = surface;
        _sink = sink;
        _root = root;
        Input = input;
        _surface.FrameDrawn += Present;
    }

    public InputRouter Input { get; }

    public FrameStatistics Frames { get; } = new();

    /// <summary>The last finished frame. The display needs it to repair what the mouse pointer covered.</summary>
    public PixelBuffer Frame => _surface.Buffer;

    /// <summary>Starts <typeparamref name="TApp"/> and shows the view from <paramref name="createView"/>.</summary>
    public static SailAvaloniaHost Start<TApp>(IFrameSink sink, Func<Control> createView)
        where TApp : Application, new()
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(createView);

        var loop = new EventLoop();
        var keyboard = new KeyboardDevice();
        var stubs = new PlatformStubs();
        Compositor? compositor = null;

        AppBuilder.Configure<TApp>()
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
                    .Bind<ICursorFactory>().ToConstant(stubs)
                    .Bind<IPlatformIconLoader>().ToConstant(stubs)
                    .Bind<IKeyboardDevice>().ToConstant(keyboard)
                    .Bind<IPlatformSettings>().ToConstant(new DefaultPlatformSettings())
                    .Bind<PlatformHotkeyConfiguration>().ToConstant(new PlatformHotkeyConfiguration(KeyModifiers.Control))
                    .Bind<KeyGestureFormatInfo>().ToConstant(new KeyGestureFormatInfo(new Dictionary<Key, string>(), meta: "Super"));
                compositor = new Compositor(null);
            }, "Sail")
            .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
            .WithInterFont()
            .SetupWithoutStarting();

        var surface = new FrameSurface(new PixelBuffer(sink.Width, sink.Height));
        var topLevel = new TopLevelImpl(compositor!, surface);
        var root = new EmbeddableControlRoot(topLevel);
        var host = new SailAvaloniaHost(loop, surface, sink, root, new InputRouter(topLevel, keyboard, new MouseDevice(), () => loop.Now));

        root.Content = createView();
        root.Prepare();
        root.StartRendering();
        return host;
    }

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

    /// <summary>Runs until nothing is left to do or <paramref name="maxTurns"/> is reached. For tests.</summary>
    internal void RunUntilIdle(int maxTurns = 500)
    {
        int idleTurns = 0;
        for (int i = 0; i < maxTurns && idleTurns < 5; i++)
        {
            if (_loop.RunOnce())
            {
                idleTurns = 0;
            }
            else
            {
                idleTurns++;
                Thread.Sleep(4);
            }
        }
    }

    private void Present()
    {
        long start = Stopwatch.GetTimestamp();
        _sink.Present(_surface.Buffer);
        Frames.Add(_surface.DrawingTime + Stopwatch.GetElapsedTime(start));
    }
}
