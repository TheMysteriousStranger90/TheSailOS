using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Packages;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>One thing a package wants to do, and whether its user allows it.</summary>
public sealed partial class PackageRightViewModel(PackageRight right, bool isAllowed, AppTextSet texts, Action<PackageRightViewModel> changed) : ObservableObject
{
    public PackageRight Right => right;

    /// <summary>What it means, in words.</summary>
    public string Text { get; } = right.Kind switch
    {
        PermissionKind.Read => TextSet.Format(texts.RightRead, right.Target),
        PermissionKind.Write => TextSet.Format(texts.RightWrite, right.Target),
        PermissionKind.Network => right.Target == "*" ? texts.RightInternet : TextSet.Format(texts.RightServer, right.Target),
        PermissionKind.Run => TextSet.Format(texts.RightRun, right.Target),
        PermissionKind.Notify => texts.RightNotify,
        _ => texts.RightSound,
    };

    /// <summary>Whether it gives away as much as the user has.</summary>
    public bool IsDangerous => right.Kind == PermissionKind.Run || (right.Kind == PermissionKind.Write && right.Target == "~");

    [ObservableProperty]
    public partial bool IsAllowed { get; set; } = isAllowed;

    partial void OnIsAllowedChanged(bool value) => changed(this);
}
