using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>An application that shows a file or a directory.</summary>
public interface IFileApp
{
    void Open(SailPath path);
}
