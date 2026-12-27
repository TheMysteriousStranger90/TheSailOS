namespace TheSailOS.Core.Tests.Fakes;

/// <summary>A folder of a test on the disk of this computer.</summary>
internal static class TestFolder
{
    /// <summary>Deletes it. A virus scanner may hold a file that was just written for a moment.</summary>
    public static void Delete(string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception exception) when (attempt < 100 && exception is (IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(20);
            }
        }
    }
}
