namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>Lets a script wait for its reader.</summary>
internal sealed class PageAnswer
{
    private readonly object _lock = new();
    private bool _isGiven;
    private string? _text;

    public void Give(string? text)
    {
        lock (_lock)
        {
            if (!_isGiven)
            {
                (_isGiven, _text) = (true, text);
                global::System.Threading.Monitor.PulseAll(_lock);
            }
        }
    }

    public string? Wait()
    {
        lock (_lock)
        {
            while (!_isGiven)
            {
                global::System.Threading.Monitor.Wait(_lock);
            }

            return _text;
        }
    }
}
