using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>Shows the packages of the user and what each one may do. A file of a package is shown here before it is installed.</summary>
public sealed partial class PackagesViewModel : ObservableObject, IFileApp, IRefreshable
{
    private readonly DesktopViewModel _desktop;
    private int _revision = -1;
    private bool _isReading;

    public PackagesViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        _desktop = desktop;
        Refresh();
    }

    public Localizer L => _desktop.L;

    public ObservableCollection<PackageItemViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    [ObservableProperty]
    public partial PackageItemViewModel? Selected { get; set; }

    /// <summary>A package from a file that is not installed yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNew))]
    public partial PackageDraft? Draft { get; private set; }

    /// <summary>What is shown on the right, or <see langword="null"/> if nothing is chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasManifest))]
    public partial PackageManifest? Manifest { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>The version, the author, and what is replaced.</summary>
    [ObservableProperty]
    public partial string Details { get; private set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<PackageRightViewModel> Rights { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasRights { get; private set; }

    [ObservableProperty]
    public partial bool CanRun { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public bool IsNew => Draft is not null;

    public bool HasManifest => Manifest is not null;

    private PackageManager Packages => _desktop.Context.Runtime.Packages;

    public void Open(SailPath path) => _ = OpenAsync(path);

    /// <summary>Looks whether the shell has changed something.</summary>
    public void Refresh()
    {
        if (!_isReading && _revision != Packages.Revision)
        {
            _ = ReadAsync();
        }
    }

    [RelayCommand]
    public async Task InstallAsync()
    {
        if (Draft is not { } draft)
        {
            return;
        }

        PackageRight[] allowed = [.. Rights.Where(static right => right.IsAllowed).Select(static right => right.Right)];
        if (await RunAsync(() => Packages.Install(_desktop.Session, draft, allowed)) is { } package)
        {
            Draft = null;
            await ReadAsync();
            Selected = Items.FirstOrDefault(item => item.Package.Name == package.Name);
            _desktop.Context.Host.Log("desktop package installed");
            _desktop.Notifications.Add(TextSet.Format(package.Manifest.Kind == PackageKind.App ? L.Current.Apps.PackageInMenu : L.Current.Apps.PackageInTerminal, Title, package.Name));
        }
    }

    /// <summary>Shows the chosen package again, and forgets the one from the file.</summary>
    [RelayCommand]
    public void Discard()
    {
        Draft = null;
        ShowSelected();
    }

    [RelayCommand]
    public async Task RemoveAsync()
    {
        if (Selected is { } item && await RunAsync(() =>
        {
            Packages.Remove(_desktop.Session, item.Package, withData: false);
            return item;
        }) is not null)
        {
            await ReadAsync();
            _desktop.Notifications.Add(TextSet.Format(L.Current.Apps.PackageRemoved, item.Title));
        }
    }

    [RelayCommand]
    public void Run()
    {
        if (Selected is { } item && _desktop.FindApp("package-" + item.Package.Name) is { } app)
        {
            _desktop.ShowApplication(app);
        }
    }

    partial void OnSelectedChanged(PackageItemViewModel? value)
    {
        if (value is not null)
        {
            Draft = null;
        }

        if (Draft is null)
        {
            ShowSelected();
        }
    }

    private async Task OpenAsync(SailPath path)
    {
        if (await RunAsync(() =>
        {
            PackageDraft read = Packages.Read(_desktop.Session, path);
            return Tuple.Create(read, Packages.Find(_desktop.Session, read.Manifest.Name));
        }) is not { } found)
        {
            return;
        }

        (PackageDraft draft, InstalledPackage? old) = found;
        Selected = null;
        Draft = draft;

        // What was forbidden once stays so, until the user decides otherwise.
        Show(draft.Manifest, old, right => old?.Manifest.Permissions.Contains(right) != true || old.Granted.Contains(right));
        _desktop.Context.Host.Log("desktop package shown");
    }

    private void ShowSelected()
    {
        if (Selected is { Package: var package })
        {
            Show(package.Manifest, null, package.Granted.Contains);
            CanRun = package.Manifest.Kind == PackageKind.App;
        }
        else
        {
            (Manifest, Rights, HasRights, CanRun) = (null, [], false, false);
        }
    }

    private void Show(PackageManifest manifest, InstalledPackage? old, Func<PackageRight, bool> isAllowed)
    {
        AppTextSet texts = L.Current.Apps;
        Manifest = manifest;
        Title = manifest.GetTitle(PackageCatalog.GetLanguage(L.Current));
        Details = string.Join("  ", new[]
        {
            $"{manifest.Name} {manifest.Version}",
            manifest.Author.Length > 0 ? TextSet.Format(texts.PackageAuthor, manifest.Author) : "",
            old is null ? "" : TextSet.Format(texts.PackageReplaces, old.Manifest.Version),
        }.Where(static part => part.Length > 0));
        Rights = [.. manifest.Permissions.Select(right => new PackageRightViewModel(right, isAllowed(right), texts, OnRightChanged))];
        HasRights = Rights.Count > 0;
        CanRun = false;
        Message = null;
    }

    /// <summary>For an installed package it counts at once. A window that is open keeps what it had.</summary>
    private void OnRightChanged(PackageRightViewModel right)
    {
        if (Draft is null && Selected is { Package: var package })
        {
            PackageRight[] allowed = [.. Rights.Where(static each => each.IsAllowed).Select(static each => each.Right)];
            _ = RunAsync(() => Packages.SetGranted(_desktop.Session, package, allowed));
        }
    }

    private async Task ReadAsync()
    {
        _isReading = true;
        int revision = Packages.Revision;
        if (await RunAsync(() => Packages.List(_desktop.Session)) is { } all)
        {
            string? selected = Selected?.Package.Name;
            string language = PackageCatalog.GetLanguage(L.Current);
            Items.Clear();
            foreach (InstalledPackage package in all)
            {
                Items.Add(new PackageItemViewModel(package, package.Manifest.GetTitle(language)));
            }

            IsEmpty = Items.Count == 0;
            Selected = Items.FirstOrDefault(item => item.Package.Name == selected);
        }

        _revision = revision;
        _isReading = false;
    }

    private async Task<T?> RunAsync<T>(Func<T> work)
        where T : class
    {
        try
        {
            T result = await _desktop.Context.RunAsync("packages", work);
            Message = null;
            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            Message = exception.Message;
            return null;
        }
    }
}
