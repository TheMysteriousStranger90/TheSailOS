using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Clock;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Player;

/// <summary>Plays the sounds of a directory, one after the other.</summary>
public sealed partial class PlayerViewModel : ObservableObject, IFileApp, ITitled, IRefreshable, IDisposable
{
    private const int Bars = 140;
    private const int VolumeStep = 10;

    private readonly DesktopViewModel _desktop;
    private readonly SoundPlayer _sound;

    /// <summary>What is loaded. It keeps its place while it is stopped.</summary>
    private WaveSource? _source;
    private bool _isRefreshing;
    private bool _isDisposed;

    /// <summary>Counts what was asked for. A file that is ready too late is not played.</summary>
    private int _listRequest;
    private int _request;

    public PlayerViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _sound = desktop.Context.Runtime.Sound;
        _ = LoadListAsync(desktop.Session.Account.HomeDirectory);
    }

    public Localizer L => _desktop.L;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<TrackViewModel> Tracks { get; private set; } = [];

    public bool IsEmpty => Tracks.Count == 0;

    [ObservableProperty]
    public partial TrackViewModel? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(HasTrack))]
    public partial TrackViewModel? Current { get; private set; }

    public bool HasTrack => Current is not null;

    public string? WindowTitle => Current?.Title;

    public string Title => Current?.Title ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayIcon))]
    [NotifyPropertyChangedFor(nameof(PlayText))]
    public partial bool IsPlaying { get; private set; }

    public string PlayIcon => IsPlaying ? "Pause" : "Play";

    public string PlayText => IsPlaying ? L.Current.Apps.Pause : L.Current.Apps.Play;

    [ObservableProperty]
    public partial IReadOnlyList<double> Levels { get; private set; } = [];

    /// <summary>From 0 to 1. The view sets it to go to another place.</summary>
    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string PositionText { get; private set; } = "";

    [ObservableProperty]
    public partial string DurationText { get; private set; } = "";

    /// <summary>Whether the first one follows the last one.</summary>
    [ObservableProperty]
    public partial bool Repeats { get; private set; }

    [ObservableProperty]
    public partial bool Shuffles { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public string VolumeText => $"{_sound.Volume} %";

    public void Open(SailPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _ = OpenAsync(path);
    }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        if (_source is not { } source)
        {
            return;
        }

        if (IsPlaying && _sound.Current != source)
        {
            // Either it is at its end, or something else plays now.
            IsPlaying = false;
            if (source.IsAtEnd)
            {
                source.Position = TimeSpan.Zero;
                PlayNext(isByItself: true);
            }
        }

        ShowPosition();
    }

    public void Dispose()
    {
        _isDisposed = true;
        if (IsPlaying)
        {
            Stop();
        }
    }

    [RelayCommand]
    public void PlayOrPause()
    {
        if (IsPlaying)
        {
            Stop();
            ShowPosition();
        }
        else if (_source is { } source)
        {
            _ = PlayAsync(source);
        }
        else if ((Selected ?? (IsEmpty ? null : Tracks[0])) is { } track)
        {
            _ = LoadAsync(track);
        }
    }

    /// <summary>Enter or a double click in the list.</summary>
    [RelayCommand]
    public void PlaySelected()
    {
        if (Selected is { } track)
        {
            _ = LoadAsync(track);
        }
    }

    [RelayCommand]
    public void ShowNext() => PlayNext(isByItself: false);

    /// <summary>First to the beginning of this one, then to the one before.</summary>
    [RelayCommand]
    public void ShowPrevious()
    {
        if (_source is { } source && source.Position > TimeSpan.FromSeconds(3))
        {
            source.Position = TimeSpan.Zero;
            ShowPosition();
        }
        else
        {
            Move(-1);
        }
    }

    [RelayCommand]
    public void ToggleRepeat() => Repeats = !Repeats;

    [RelayCommand]
    public void ToggleShuffle() => Shuffles = !Shuffles;

    [RelayCommand]
    public async Task ChangeVolumeAsync(string step)
    {
        int volume = Math.Clamp(_sound.Volume + (step == "+" ? VolumeStep : -VolumeStep), 0, 100);
        Message = null;
        await RunAsync(() => _sound.Volume = volume);
        OnPropertyChanged(nameof(VolumeText));
    }

    partial void OnProgressChanged(double value)
    {
        if (!_isRefreshing && _source is { } source)
        {
            source.Position = source.Duration * value;
            ShowPosition();
        }
    }

    private void PlayNext(bool isByItself)
    {
        if (Tracks.Count == 0 || (isByItself && !Repeats && !Shuffles && Current == Tracks[^1]))
        {
            return;
        }

        // Not the same one twice, if there is a choice.
        Move(Shuffles && Tracks.Count > 1 ? Random.Shared.Next(1, Tracks.Count) : 1);
    }

    private void Move(int step)
    {
        if (Tracks.Count > 0)
        {
            int index = Current is null ? -1 : Tracks.ToList().IndexOf(Current);
            _ = LoadAsync(Tracks[(index + step + Tracks.Count) % Tracks.Count]);
        }
    }

    private async Task OpenAsync(SailPath path)
    {
        await LoadListAsync(path.Parent);
        if (Tracks.FirstOrDefault(track => track.Path == path) is { } track)
        {
            await LoadAsync(track);
        }
    }

    private async Task LoadListAsync(SailPath directory)
    {
        int request = ++_listRequest;
        await RunAsync(() =>
        {
            FileEntry[] files = [.. _desktop.Context.Runtime.System.Files.List(_desktop.Session.Identity, directory).Where(entry => FileKinds.Get(entry) == FileKind.Sound)];
            return files;
        }, files => Tracks = [.. files.Select(entry => new TrackViewModel(entry) { IsCurrent = entry.Path == Current?.Path })],

        // The music of the user is looked for at the beginning. A file that is opened at once brings the list of its own directory.
        () => request == _listRequest);
    }

    private async Task LoadAsync(TrackViewModel track)
    {
        int request = ++_request;
        Message = null;
        await RunAsync(() => _sound.Open(_desktop.Context.Runtime.System.Files, _desktop.Session.Identity, track.Path), source =>
        {
            _source = source;
            Levels = [];
            Current = Selected = track;
            foreach (TrackViewModel other in Tracks)
            {
                other.IsCurrent = other == track;
            }

            DurationText = ClockViewModel.Format(source.Duration, hasTenths: false);
            _ = PlayAsync(source);
            _ = ShowLevelsAsync(source, request);
        }, () => request == _request && !_isDisposed);
    }

    /// <summary>The picture of the sound comes later, so that a long file begins to play at once.</summary>
    private Task ShowLevelsAsync(WaveSource source, int request) =>
        RunAsync(() => source.GetLevels(Bars), levels => Levels = levels, () => request == _request);

    private async Task PlayAsync(WaveSource source)
    {
        if (source.IsAtEnd)
        {
            source.Position = TimeSpan.Zero;
        }

        // Stopping the sound before takes a moment.
        await RunAsync(() => !_isDisposed && _sound.Play(source), isStarted =>
        {
            IsPlaying = isStarted && !_isDisposed;
            Message = isStarted ? null : _desktop.Context.Texts.NoSoundCard;
            ShowPosition();
            _desktop.Context.Host.Log(isStarted ? "player plays" : "player has no sound card");
        });
    }

    private void Stop()
    {
        IsPlaying = false;

        // Something else may have begun to play meanwhile, and a tone may sound over the music.
        if (_source is { } source)
        {
            _sound.Stop(source);
        }
    }

    private void ShowPosition()
    {
        if (_source is { } source)
        {
            _isRefreshing = true;
            Progress = source.Duration > TimeSpan.Zero ? source.Position / source.Duration : 0;
            _isRefreshing = false;
            PositionText = ClockViewModel.Format(source.Position, hasTenths: false);
        }
    }

    private Task RunAsync(Action work) => RunAsync(
        () =>
        {
            work();
            return true;
        }, static _ => { });

    /// <summary>
    /// Works on another thread. Several of these may be on their way at once and end in any order, so none of them takes away the
    /// message of another one: only something new that the user does.
    /// </summary>
    /// <param name="work">What to do there.</param>
    /// <param name="show">Shows the result.</param>
    /// <param name="isWanted">Whether anybody still waits for it. What comes too late shows neither a result nor a mistake.</param>
    private async Task RunAsync<T>(Func<T> work, Action<T> show, Func<bool>? isWanted = null)
    {
        try
        {
            T result = await _desktop.Context.RunAsync("player", work);
            if (isWanted?.Invoke() != false)
            {
                show(result);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (isWanted?.Invoke() != false)
            {
                Message = exception.Message;
            }
        }
    }
}
