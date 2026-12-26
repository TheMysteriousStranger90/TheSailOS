using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Processes;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Monitor;

/// <summary>A process in the list. It stays the same object while the process lives, so that a selection stays too.</summary>
public sealed class ProcessRowViewModel(SailProcess process, Localizer localizer) : ObservableObject
{
    public SailProcess Process => process;

    public int Id => process.Id;

    public string Name => process.Name;

    public string Owner => process.Owner;

    public string KindText => localizer.Current.Apps.ProcessKinds[(int)process.Kind];

    public double Percent { get; private set; }

    public string PercentText => string.Create(CultureInfo.InvariantCulture, $"{Percent:0} %");

    public string TimeText => string.Create(CultureInfo.InvariantCulture, $"{process.ProcessorTime.TotalSeconds:0.0} s");

    public void Update(double percent)
    {
        Percent = percent;
        OnPropertyChanged(string.Empty);
    }
}
