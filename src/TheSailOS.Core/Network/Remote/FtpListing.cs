using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Remote;

/// <summary>Lists of files as FTP clients understand them. The disk keeps no times, so there are none.</summary>
internal static class FtpListing
{
    /// <summary>As <c>ls -l</c> prints it. A time has to be there, so it is always the same one.</summary>
    public static string Format(FileEntry entry) => string.Create(
        CultureInfo.InvariantCulture,
        $"{(entry.IsDirectory ? 'd' : '-')}{ToUnix(entry.Ownership.Permissions.ToString())} 1 {entry.Ownership.Owner,-8} {entry.Ownership.Group,-8} {entry.Size,12} Jan 01  2000 {entry.Name}");

    /// <summary>The form for programs (RFC 3659).</summary>
    public static string Describe(FileEntry entry) => entry.IsDirectory
        ? $"type=dir;perm=cdeflmp; {entry.Name}"
        : string.Create(CultureInfo.InvariantCulture, $"type=file;size={entry.Size};perm=adfrw; {entry.Name}");

    /// <summary>Permissions are nine letters here too; whatever else they are, the client gets nine.</summary>
    private static string ToUnix(string permissions) => permissions.Length == 9 ? permissions : "rw-r--r--";
}
