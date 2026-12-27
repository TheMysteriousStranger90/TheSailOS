using TheSailOS.Core.Games;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>The result is how often somebody has won one after the other. Against the hard level that never happens.</summary>
public sealed class TicTacToeViewModel : GameViewModel
{
    private const int Easy = 0;
    private const int Hard = 2;
    private const double Carelessness = 0.45;

    private int _wins;
    private bool _isCounted;

    public TicTacToeViewModel(DesktopViewModel desktop)
        : base(desktop, Easy, Hard)
    {
        Game = Create();
        _ = LoadAsync();
    }

    public TicTacToeGame Game { get; private set; }

    public override bool IsOver => Game.IsOver;

    public override string KeysText => Texts.TicTacToeKeys;

    public override IReadOnlyList<GameFact> Facts => [new(Texts.WinsInARow, FormatNumber(_wins))];

    protected override string ScoreName => Level == 0 ? "tictactoe-easy" : "tictactoe-hard";

    protected override int Points => _wins;

    protected override string OverText => Game.Winner switch
    {
        TicTacToeGame.Player => Texts.YouWin,
        TicTacToeGame.Computer => Texts.ComputerWins,
        _ => Texts.NobodyWins,
    };

    /// <param name="field">From 0, row by row.</param>
    public void Play(int field)
    {
        if (Game.Play(field))
        {
            if (Game.IsOver && !_isCounted)
            {
                _isCounted = true;
                _wins += Game.Winner == TicTacToeGame.Player ? 1 : 0;
                if (Game.Winner == TicTacToeGame.Computer)
                {
                    SaveWins();
                }
            }

            NoteChange();
        }
    }

    public override void Dispose()
    {
        SaveWins();
        base.Dispose();
    }

    protected override void Reset()
    {
        Game = Create();
        _isCounted = false;

        // Every other game the computer begins.
        if (Random.Shared.Next(2) == 0)
        {
            Game.PlayComputer();
        }
    }

    /// <summary>The series goes on over many games, so the end of one means nothing.</summary>
    protected override void Record()
    {
    }

    private TicTacToeGame Create() => new(Random.Shared, Level == 0 ? Carelessness : 0);

    private void SaveWins()
    {
        if (_wins > 0)
        {
            Save(ScoreName, _wins);
            _wins = 0;
        }
    }
}
