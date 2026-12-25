using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Panels;

public sealed partial class SoundPanelViewModel : PanelViewModel
{
    private int _saved;

    public SoundPanelViewModel(DesktopContext context)
        : base(context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _saved = context.Runtime.Sound.Volume;
        Volume = _saved;
    }

    public override string Id => "sound";

    public bool IsAvailable => Context.Runtime.Sound.IsAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeText))]
    public partial double Volume { get; set; }

    public string VolumeText => $"{(int)Volume} %";

    /// <summary>The volume is written to the disk, so it is not set for every step of the slider.</summary>
    public override void Refresh()
    {
        int volume = (int)Volume;
        if (volume != _saved)
        {
            _saved = volume;
            Context.Runtime.Sound.Volume = volume;
        }
    }

    public override void OnClosed() => Refresh();

    [RelayCommand]
    private void Test()
    {
        Refresh();
        Context.Runtime.Sound.Beep(660, 400);
    }
}
