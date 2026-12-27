using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>What all games have in common: levels, pause, points and the best results. The board draws the rest.</summary>
public abstract partial class GameViewModel : ObservableObject, IRefreshable, IDisposable
{
    private readonly DesktopViewModel _desktop;
    private InterfaceLanguage _language;
    private bool _isRecorded;

    /// <param name="desktop">The desktop.</param>
    /// <param name="levelNames">The levels from easy to hard, as places in <c>AppTextSet.Difficulties</c>, or nothing.</param>
    protected GameViewModel(DesktopViewModel desktop, params IReadOnlyList<int> levelNames)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        ArgumentNullException.ThrowIfNull(levelNames);

        _desktop = desktop;
        _language = L.Language;
        Levels = [.. levelNames.Select((name, number) => new GameLevelViewModel(this, number, name))];
    }

    /// <summary>Raised when the board has to be drawn anew.</summary>
    public event Action? Changed;

    public Localizer L => _desktop.L;

    public IReadOnlyList<GameLevelViewModel> Levels { get; }

    /// <summary>The chosen one, from 0.</summary>
    public int Level { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning), nameof(Headline), nameof(PauseText))]
    public partial bool IsPaused { get; private set; }

    /// <summary>Whether the game goes on by itself, so that the board has to call <see cref="Tick"/>.</summary>
    public bool IsRunning => HasClock && !IsPaused && !IsOver;

    /// <summary>Whether time matters in this game.</summary>
    public virtual bool HasClock => false;

    public abstract bool IsOver { get; }

    public abstract string KeysText { get; }

    /// <summary>The numbers beside the board.</summary>
    public abstract IReadOnlyList<GameFact> Facts { get; }

    /// <summary>Stands over the board, or <see langword="null"/>.</summary>
    public string? Headline => IsOver ? OverText : IsPaused ? L.Current.Apps.GamePaused : null;

    public string PauseText => IsPaused ? L.Current.Apps.Resume : L.Current.Apps.Pause;

    /// <summary>The best results, the best first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    public partial IReadOnlyList<string> Best { get; private set; } = [];

    public bool HasNoResults => Best.Count == 0;

    /// <summary>The place that the last result got, or nothing.</summary>
    [ObservableProperty]
    public partial string PlaceText { get; private set; } = "";

    protected AppTextSet Texts => L.Current.Apps;

    /// <summary>The name of the game and its level in the table of the best results.</summary>
    protected abstract string ScoreName { get; }

    /// <summary>What the player has reached so far; 0 for nothing.</summary>
    protected abstract int Points { get; }

    protected virtual string OverText => Texts.GameOver;

    public void Refresh()
    {
        if (_language != L.Language)
        {
            _language = L.Language;
            OnPropertyChanged(string.Empty);
            foreach (GameLevelViewModel level in Levels)
            {
                level.Refresh();
            }
        }
    }

    public virtual void Dispose()
    {
        Record();
        GC.SuppressFinalize(this);
    }

    [RelayCommand]
    public void StartNew()
    {
        Record();
        _isRecorded = false;
        IsPaused = false;
        PlaceText = "";
        Reset();
        NoteChange();
        _desktop.Context.Host.Log("game started");
    }

    [RelayCommand]
    public void TogglePause()
    {
        if (HasClock && !IsOver)
        {
            IsPaused = !IsPaused;
            Changed?.Invoke();
        }
    }

    /// <summary>The player looks at something else.</summary>
    public void Pause()
    {
        if (IsRunning)
        {
            TogglePause();
        }
    }

    public void ChooseLevel(int number)
    {
        if (number != Level)
        {
            // The old game still counts for the old level.
            Record();
            Level = number;
            foreach (GameLevelViewModel level in Levels)
            {
                level.Refresh();
            }

            StartNew();
            _ = LoadAsync();
        }
    }

    /// <summary>Time goes by.</summary>
    /// <param name="time">Since the last call.</param>
    public virtual void Tick(TimeSpan time)
    {
    }

    /// <summary>Begins a game with the chosen level.</summary>
    protected abstract void Reset();

    /// <summary>Writes the numbers and the board anew, and the result if the game is over.</summary>
    protected void NoteChange()
    {
        OnPropertyChanged(nameof(Facts));
        OnPropertyChanged(nameof(IsOver));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(Headline));
        Changed?.Invoke();
        if (IsOver)
        {
            Record();
        }
    }

    /// <summary>Only the numbers beside the board.</summary>
    protected void NoteTime() => OnPropertyChanged(nameof(Facts));

    /// <summary>Loads the best results. Called at the end of each constructor.</summary>
    protected Task LoadAsync()
    {
        string name = ScoreName;
        return RunAsync(() => (null, _desktop.Context.Runtime.Scores.GetBest(_desktop.Session, name)));
    }

    protected static string FormatTime(int seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");

    protected static string FormatNumber(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>How a result is written.</summary>
    protected virtual string FormatPoints(int points) => FormatNumber(points);

    /// <summary>Writes the result down, once for each game.</summary>
    protected virtual void Record()
    {
        if (!_isRecorded && Points > 0)
        {
            _isRecorded = true;
            Save(ScoreName, Points);
        }
    }

    protected void Save(string name, int points) => _ = RunAsync(() =>
    {
        HighScoreTable scores = _desktop.Context.Runtime.Scores;
        int? place = scores.Add(_desktop.Session, name, points);
        return (place, scores.GetBest(_desktop.Session, name));
    });

    private async Task RunAsync(Func<(int? Place, IReadOnlyList<HighScore> Best)> work)
    {
        try
        {
            (int? place, IReadOnlyList<HighScore> best) = await _desktop.Context.RunAsync("game", work);
            Best = [.. best.Select((score, index) => $"{index + 1}.  {FormatPoints(score.Points)}")];
            PlaceText = place is { } reached ? TextSet.Format(Texts.PlaceReached, reached) : PlaceText;
            _desktop.Context.Host.Log(place is null ? "game results loaded" : "game result saved");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The game itself goes on without the table.
            PlaceText = exception.Message;
        }
    }
}
