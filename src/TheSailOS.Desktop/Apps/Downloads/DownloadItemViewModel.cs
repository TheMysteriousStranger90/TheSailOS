using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Downloads;

/// <summary>One line in the list of downloads.</summary>
public sealed partial class DownloadItemViewModel(DownloadsViewModel owner, Download download) : ObservableObject
{
    public string Id => download.Id;

    public string Name => download.Target.Name;

    public string Server => download.Address.Host;

    public bool IsActive => download.IsActive;

    public bool IsDone => download.State == DownloadState.Done;

    public bool CanResume => download.State is DownloadState.Paused or DownloadState.Failed;

    public bool HasFailed => download.State == DownloadState.Failed;

    public double Percent => download.Percent ?? 0;

    /// <summary>Whether nobody knows how much will come.</summary>
    public bool IsLengthUnknown => download is { State: DownloadState.Running, Percent: null };

    public bool ShowsProgress => !IsDone;

    public string StatusText
    {
        get
        {
            AppTextSet texts = owner.L.Current.Apps;
            string size = download is { Total: { } total, State: not DownloadState.Done }
                ? TextSet.Format(texts.MemoryUse, ByteText.Format(download.Received), ByteText.Format(total))
                : ByteText.Format(download.Received);
            return download.State switch
            {
                DownloadState.Failed => download.Error ?? "",
                DownloadState.Running when download.BytesPerSecond > 0 => $"{size}, {ByteText.Format(download.BytesPerSecond)}/s{(download.TimeLeft is { } left ? $", {left:m\\:ss}" : "")}",
                DownloadState.Waiting => texts.DownloadWaits,
                DownloadState.Paused => $"{texts.DownloadPaused}, {size}",
                _ => size,
            };
        }
    }

    /// <summary>The checksum of a complete file, to compare it with the one on a page.</summary>
    public string? Checksum => IsDone && download.Checksum is { } sum ? $"SHA-256 {sum}" : null;

    internal void Update(Download current)
    {
        if (current != download)
        {
            download = current;
            OnPropertyChanged(string.Empty);
        }
    }

    [RelayCommand]
    private Task<bool> PauseAsync() => owner.RunAsync((downloads, session) => downloads.Pause(session, Id));

    [RelayCommand]
    private Task<bool> ResumeAsync() => owner.RunAsync((downloads, session) => downloads.Resume(session, Id));

    [RelayCommand]
    private Task<bool> RemoveAsync() => owner.RunAsync((downloads, session) => downloads.Remove(session, Id));

    [RelayCommand]
    private Task OpenAsync() => owner.OpenAsync(download.Target);
}
