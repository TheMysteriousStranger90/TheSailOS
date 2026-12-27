using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Downloads;

/// <summary>What is being loaded from the web, and what was.</summary>
public sealed partial class DownloadsViewModel : ObservableObject, IRefreshable
{
    private readonly DesktopViewModel _desktop;
    private bool _isReading;

    public DownloadsViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        Refresh();
    }

    public Localizer L => _desktop.L;

    public ObservableCollection<DownloadItemViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    [ObservableProperty]
    public partial string AddressText { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        if (!_isReading)
        {
            _ = ReadAsync();
        }
    }

    [RelayCommand]
    public async Task AddAsync()
    {
        if (!WebAddress.TryParse(AddressText, out Uri? address))
        {
            Message = L.Current.Apps.AddressWrong;
            return;
        }

        if (await RunAsync((downloads, session) => downloads.Add(session, address, BrowserViewModel.GetDownloadFolder(_desktop))))
        {
            AddressText = "";
        }
    }

    [RelayCommand]
    public void OpenFolder() => _desktop.OpenWith("files", _desktop.Session.Account.HomeDirectory.Combine("Downloads"));

    internal async Task<bool> RunAsync(Action<DownloadManager, ShellSession> action)
    {
        try
        {
            await _desktop.Context.RunAsync("downloads", () =>
            {
                action(_desktop.Context.Runtime.Downloads, _desktop.Session);
                return true;
            });
            Message = null;
            await ReadAsync();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message = exception.Message;
            return false;
        }
    }

    internal async Task OpenAsync(SailPath path)
    {
        try
        {
            _desktop.OpenFile(await _desktop.Context.RunAsync("downloads", () => _desktop.Context.Runtime.System.Files.GetEntry(_desktop.Session.Identity, path)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // It was moved or deleted meanwhile.
            Message = exception.Message;
        }
    }

    private async Task ReadAsync()
    {
        _isReading = true;
        try
        {
            IReadOnlyList<Download> all = await _desktop.Context.RunAsync("downloads", () => _desktop.Context.Runtime.Downloads.GetAll(_desktop.Session));
            for (int i = 0; i < all.Count; i++)
            {
                // New ones come to the top, so the lines below keep their place.
                while (i < Items.Count && Items[i].Id != all[i].Id && all.All(download => download.Id != Items[i].Id))
                {
                    Items.RemoveAt(i);
                }

                if (i < Items.Count && Items[i].Id == all[i].Id)
                {
                    Items[i].Update(all[i]);
                }
                else
                {
                    Items.Insert(i, new DownloadItemViewModel(this, all[i]));
                }
            }

            while (Items.Count > all.Count)
            {
                Items.RemoveAt(Items.Count - 1);
            }

            IsEmpty = Items.Count == 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = exception.Message;
        }
        finally
        {
            _isReading = false;
        }
    }
}
