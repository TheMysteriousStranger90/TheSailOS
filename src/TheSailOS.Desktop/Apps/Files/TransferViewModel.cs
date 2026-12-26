using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>A large copy that is being made, at the bottom of the files.</summary>
public sealed partial class TransferViewModel(FileTransfer transfer, Localizer localizer) : ObservableObject
{
    public FileTransfer Transfer => transfer;

    public Localizer L => localizer;

    public string Text => TextSet.Format(localizer.Current.Apps.Copying, transfer.Source.Name, ByteText.Format(transfer.Done), ByteText.Format(transfer.Size));

    public double Percent => transfer.Size == 0 ? 0 : 100.0 * transfer.Done / transfer.Size;

    /// <summary>Called twice a second.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Cancel() => transfer.Cancel();
}
