using System.Net;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// Decides who gets in from other machines, for all servers together, and knows who is in. An address that guesses
/// passwords is kept out before the account is locked: otherwise anybody in the network could lock out its owner.
/// </summary>
public sealed class RemoteAccess
{
    public const string LocalOnlySetting = "remote.local-only";
    public const string IdleSetting = "remote.idle-minutes";

    private const int MaximumOpen = 24;
    private const int MaximumOpenPerAddress = 10;
    private const int MaximumFailures = 3;
    private const int MaximumBlockDoublings = 8;
    private const int MaximumRemembered = 500;
    private const int MaximumAttempts = 30;
    private static readonly TimeSpan s_firstBlock = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private readonly SailSystem _system;
    private readonly SessionTable _sessions;
    private readonly INetworkControl _network;
    private readonly Dictionary<string, int> _open = [];
    private readonly Dictionary<string, (int Failures, DateTimeOffset BlockedUntil)> _failures = [];
    private readonly SortedDictionary<int, RemoteConnection> _connections = [];
    private readonly List<RemoteAttempt> _attempts = [];
    private int _lastId;

    public RemoteAccess(SailSystem system, SessionTable sessions, INetworkControl network)
    {
        ArgumentNullException.ThrowIfNull(system);

        _system = system;
        _sessions = sessions;
        _network = network;
    }

    /// <summary>Everybody who is logged in, the longest first.</summary>
    public IReadOnlyList<RemoteConnection> Connections
    {
        get
        {
            lock (_lock)
            {
                return [.. _connections.Values];
            }
        }
    }

    /// <summary>The last logins, right and wrong ones, the newest first.</summary>
    public IReadOnlyList<RemoteAttempt> Attempts
    {
        get
        {
            lock (_lock)
            {
                return [.. _attempts];
            }
        }
    }

    /// <summary>How long nothing may happen before a connection ends.</summary>
    public TimeSpan IdleTime => TimeSpan.FromMinutes(_system.Settings[IdleSetting]);

    /// <summary>Whether an address belongs to a network at home or at work, not to the internet.</summary>
    public static bool IsLocal(IPAddress address, NetworkStatus status)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(status);

        byte[] bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
        {
            return false;
        }

        bool isPrivate = bytes[0] is 10 or 127
            || (bytes[0] == 172 && bytes[1] is >= 16 and < 32)
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 169 && bytes[1] == 254);
        return isPrivate || (status is { Address: { } own, Mask: { } mask } && IsSameNetwork(bytes, own.GetAddressBytes(), mask.GetAddressBytes()));
    }

    /// <summary>Somebody wants to connect. Whoever gets a place has to give it back with <see cref="Leave"/>.</summary>
    /// <returns>Whether to talk to this address at all.</returns>
    internal bool TryEnter(IPAddress address)
    {
        string name = address.ToString();
        if (_system.Settings[LocalOnlySetting] == 1 && !IsLocal(address, _network.GetStatus()))
        {
            return false;
        }

        lock (_lock)
        {
            int open = _open.GetValueOrDefault(name);
            if (IsBlocked(name) || open >= MaximumOpenPerAddress || _open.Values.Sum() >= MaximumOpen)
            {
                return false;
            }

            _open[name] = open + 1;
            return true;
        }
    }

    internal void Leave(IPAddress address)
    {
        string name = address.ToString();
        lock (_lock)
        {
            if (_open.TryGetValue(name, out int open) && open > 1)
            {
                _open[name] = open - 1;
            }
            else
            {
                _open.Remove(name);
            }
        }
    }

    /// <summary>
    /// Checks a password. Never the login of the console: that one lets anybody in on a live system, and creates the
    /// first administrator on a new one.
    /// </summary>
    /// <returns>The account, or <see langword="null"/>. Why it was refused is not told, because it would help to guess.</returns>
    internal UserAccount? SignIn(RemoteProtocol protocol, IPAddress address, string name, string password)
    {
        string from = address.ToString();
        lock (_lock)
        {
            if (IsBlocked(from))
            {
                return null;
            }
        }

        LoginResult result = _system.Authenticator.Login(name, password);
        UserAccount? account = result.Status == LoginStatus.Success ? result.Account : null;
        if (account is not null && password == DefaultAccount.Password)
        {
            // Everybody knows this one. To the other side it looks like any wrong password.
            _system.Log.Write(EventLevel.Warning, account.Name, "The default password is not accepted over the network. Change it first");
            account = null;
        }

        Remember(new RemoteAttempt(_system.Clock.GetUtcNow(), protocol, from, account?.Name));
        if (account is not null)
        {
            lock (_lock)
            {
                _failures.Remove(from);
            }

            _system.Log.Write(EventLevel.Info, account.Name, $"Login with {protocol} from {from}");
            return account;
        }

        // An expired password has to be changed at the machine itself, not over the network.
        NoteFailure(protocol, from);
        return null;
    }

    /// <summary>Somebody is in. The user is told about it, wherever they work.</summary>
    internal RemoteConnection Add(RemoteProtocol protocol, IPAddress address, string userName, Action close)
    {
        RemoteConnection connection;
        lock (_lock)
        {
            connection = new RemoteConnection(++_lastId, protocol, address.ToString(), userName, _system.Clock.GetUtcNow(), close);
            _connections.Add(connection.Id, connection);
        }

        _sessions.Notify(userName, $"{protocol}: {connection.Address}");
        return connection;
    }

    internal void Remove(RemoteConnection connection)
    {
        lock (_lock)
        {
            _connections.Remove(connection.Id);
        }
    }

    /// <summary>Ends a connection.</summary>
    /// <param name="identity">Who wants it. Users may end their own ones, administrators all.</param>
    /// <param name="id">Its number.</param>
    /// <returns>Whether it was there.</returns>
    public bool Disconnect(Identity identity, int id)
    {
        ArgumentNullException.ThrowIfNull(identity);

        RemoteConnection? connection;
        lock (_lock)
        {
            connection = _connections.GetValueOrDefault(id);
        }

        if (connection is null)
        {
            return false;
        }

        if (!identity.IsAdministrator && !identity.Is(connection.UserName))
        {
            throw new UnauthorizedAccessException("This connection belongs to somebody else.");
        }

        _system.Log.Write(EventLevel.Info, identity.Name, $"Ended the {connection.Protocol} connection of {connection.UserName} from {connection.Address}");
        connection.Close();
        Remove(connection);
        return true;
    }

    private static bool IsSameNetwork(byte[] first, byte[] second, byte[] mask)
    {
        // A mask of zeros would make the whole internet a neighbour.
        bool isSame = mask is [255, ..];
        for (int i = 0; i < first.Length && i < second.Length && i < mask.Length; i++)
        {
            isSame &= (first[i] & mask[i]) == (second[i] & mask[i]);
        }

        return isSame;
    }

    private bool IsBlocked(string address) => _failures.TryGetValue(address, out var known) && known.BlockedUntil > _system.Clock.GetUtcNow();

    private void Remember(RemoteAttempt attempt)
    {
        lock (_lock)
        {
            _attempts.Insert(0, attempt);
            if (_attempts.Count > MaximumAttempts)
            {
                _attempts.RemoveAt(MaximumAttempts);
            }
        }
    }

    private void NoteFailure(RemoteProtocol protocol, string address)
    {
        TimeSpan block = TimeSpan.Zero;
        lock (_lock)
        {
            if (_failures.Count >= MaximumRemembered)
            {
                _failures.Clear();
            }

            int failures = _failures.GetValueOrDefault(address).Failures + 1;
            if (failures % MaximumFailures == 0)
            {
                block = s_firstBlock * (1 << Math.Min((failures / MaximumFailures) - 1, MaximumBlockDoublings));
            }

            _failures[address] = (failures, block > TimeSpan.Zero ? _system.Clock.GetUtcNow() + block : default);
        }

        _system.Log.Write(EventLevel.Warning, Identity.SystemName, block > TimeSpan.Zero
            ? $"{protocol} login from {address} refused, the address is blocked for {block.TotalMinutes:0} min"
            : $"{protocol} login from {address} refused");
    }
}
