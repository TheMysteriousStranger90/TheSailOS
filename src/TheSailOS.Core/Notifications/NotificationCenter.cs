namespace TheSailOS.Core.Notifications;

/// <summary>What one user was told during a session. Used from one thread.</summary>
public sealed class NotificationCenter(TimeProvider clock)
{
    private const int MaximumKept = 50;

    private readonly List<Notification> _items = [];
    private int _lastId;

    public event EventHandler? Changed;

    /// <summary>Raised for those that should pop up, not for those that wait silently.</summary>
    public event Action<Notification>? Shown;

    /// <summary>The newest first.</summary>
    public IReadOnlyList<Notification> Items => _items;

    public int UnreadCount { get; private set; }

    /// <summary>Do not disturb: new notifications are only collected.</summary>
    public bool IsQuiet { get; set; }

    public void Add(string text, bool isImportant = false)
    {
        var notification = new Notification(++_lastId, clock.GetLocalNow(), text, isImportant);
        _items.Insert(0, notification);
        if (_items.Count > MaximumKept)
        {
            _items.RemoveAt(MaximumKept);
        }

        UnreadCount = Math.Min(UnreadCount + 1, _items.Count);
        Changed?.Invoke(this, EventArgs.Empty);
        if (!IsQuiet || isImportant)
        {
            Shown?.Invoke(notification);
        }
    }

    public void MarkRead()
    {
        if (UnreadCount > 0)
        {
            UnreadCount = 0;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Remove(Notification notification)
    {
        if (_items.Remove(notification))
        {
            UnreadCount = Math.Min(UnreadCount, _items.Count);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Clear()
    {
        _items.Clear();
        UnreadCount = 0;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
