namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// What scripts keep for their site (<c>localStorage</c>). It stays in memory until the user logs out and never reaches the
/// disk. Several pages use it at once.
/// </summary>
public sealed class PageStorage
{
    private const int MaximumLength = 1_000_000;
    private const int MaximumSites = 60;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Dictionary<string, string>> _sites = [];

    public string? Get(string site, string key)
    {
        lock (_lock)
        {
            return _sites.GetValueOrDefault(site)?.GetValueOrDefault(key);
        }
    }

    public IReadOnlyList<string> GetKeys(string site)
    {
        lock (_lock)
        {
            return [.. _sites.GetValueOrDefault(site)?.Keys ?? Enumerable.Empty<string>()];
        }
    }

    /// <param name="site">The server with its port.</param>
    /// <param name="key">The name.</param>
    /// <param name="value">What to keep, or <see langword="null"/> to forget it.</param>
    /// <returns>Whether there was room.</returns>
    public bool Set(string site, string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (_lock)
        {
            if (!_sites.TryGetValue(site, out Dictionary<string, string>? kept))
            {
                if (_sites.Count >= MaximumSites)
                {
                    return false;
                }

                _sites[site] = kept = [];
            }

            if (value is null)
            {
                kept.Remove(key);
                return true;
            }

            if (kept.Where(pair => pair.Key != key).Sum(static pair => pair.Key.Length + pair.Value.Length) + key.Length + value.Length > MaximumLength)
            {
                return false;
            }

            kept[key] = value;
            return true;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _sites.Clear();
        }
    }
}
