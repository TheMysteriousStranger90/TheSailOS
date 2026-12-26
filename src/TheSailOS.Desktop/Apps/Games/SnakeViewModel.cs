using TheSailOS.Core.Games;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class SnakeViewModel : GameViewModel
{
    private const int Width = 24;
    private const int Height = 18;
    private const int SlowestStep = 170;
    private const int FastestStep = 70;

    private TimeSpan _waited;

    public SnakeViewModel(DesktopViewModel desktop)
        : base(desktop) => _ = LoadAsync();

    public SnakeGame Game { get; private set; } = new(Width, Height, Random.Shared);

    public override bool HasClock => true;

    public override bool IsOver => Game.IsOver;

    public override string KeysText => Texts.SnakeKeys;

    public override IReadOnlyList<GameFact> Facts => [new(Texts.Points, FormatNumber(Game.Score))];

    protected override string ScoreName => "snake";

    protected override int Points => Game.Score;

    /// <summary>The snake gets faster the longer it is.</summary>
    private TimeSpan Interval => TimeSpan.FromMilliseconds(Math.Max(FastestStep, SlowestStep - (Game.Score / 3)));

    public void Turn(Direction direction)
    {
        if (IsPaused)
        {
            TogglePause();
        }

        Game.Turn(direction);
    }

    public override void Tick(TimeSpan time)
    {
        _waited += time;
        if (IsRunning && _waited >= Interval)
        {
            // Never two steps at once: after a slow frame nobody could have steered.
            _waited = TimeSpan.Zero;
            Game.Step();
            NoteChange();
        }
    }

    protected override void Reset()
    {
        Game = new SnakeGame(Width, Height, Random.Shared);
        _waited = TimeSpan.Zero;
    }
}
