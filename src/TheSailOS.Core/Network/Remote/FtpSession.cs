using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Remote;

/// <summary>One client of the <see cref="FtpServer"/> (RFC 959, 2228, 2428, 3659, 4217). Only passive transfers: this machine never connects to others.</summary>
internal sealed class FtpSession(SystemRuntime runtime, SailProcess process, Socket socket, IPAddress address) : IDisposable
{
    private const int TimeoutMilliseconds = 15_000;
    private const int MaximumLine = 2048;
    private const int MaximumWrongCommands = 30;
    private const int PieceSize = 256 * 1024;

    /// <summary>Stays free, so that the system can go on working.</summary>
    private const long SpareSpace = 4 * 1024 * 1024;

    private readonly byte[] _buffer = new byte[1024];
    private Stream _stream = new NetworkStream(socket, ownsSocket: false) { ReadTimeout = TimeoutMilliseconds, WriteTimeout = TimeoutMilliseconds };
    private int _start;
    private int _end;
    private bool _isEncrypted;
    private bool _encryptsData;
    private string? _name;
    private Identity? _identity;
    private RemoteConnection? _connection;
    private volatile bool _isClosing;
    private SailPath _directory = SailPath.Root;
    private SailPath? _renamed;
    private long _offset;
    private TcpListener? _data;

    private FileService Files => runtime.System.Files;

    private bool RequiresEncryption => runtime.System.Settings[FtpServer.EncryptedSetting] == 1;

    public void Run()
    {
        Reply(220, $"{ProductInfo.Name}");
        int wrong = 0;
        while (ReadLine() is { } line)
        {
            int space = line.IndexOf(' ', StringComparison.Ordinal);
            string command = (space < 0 ? line : line[..space]).ToUpperInvariant();
            string argument = space < 0 ? "" : line[(space + 1)..];
            if (command == "QUIT")
            {
                Reply(221, "Goodbye");
                return;
            }

            try
            {
                if (!(TryPrepare(command, argument) || (_identity is null ? RefuseStranger() : TryExecute(command, argument))))
                {
                    Reply(502, "Not supported");
                    if (++wrong > MaximumWrongCommands)
                    {
                        return;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                Reply(550, "Access denied");
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or ArgumentException or IOException { InnerException: null })
            {
                Reply(550, OneLine(exception.Message));
            }
        }
    }

    public void Dispose()
    {
        _data?.Stop();
        _stream.Dispose();
        if (_connection is not null)
        {
            runtime.Remote.Remove(_connection);
        }
    }

    private static string OneLine(string text) => string.Concat(text.Select(static character => char.IsControl(character) ? ' ' : character));

    private bool RefuseStranger()
    {
        Reply(530, "Log in first");
        return true;
    }

    /// <summary>What is allowed before the login.</summary>
    private bool TryPrepare(string command, string argument)
    {
        switch (command)
        {
            case "AUTH" when argument.ToUpperInvariant() is "TLS" or "TLS-C" or "SSL" && !_isEncrypted:
                Reply(234, "Go ahead");

                // What came before the encryption may be from somebody in between.
                _start = _end = 0;
                _stream = SecureServerStream.Accept(socket, runtime.Certificate.Get(), TimeoutMilliseconds);
                _isEncrypted = true;
                (_name, _identity) = (null, null);
                return true;
            case "PBSZ" when _isEncrypted:
                Reply(200, "PBSZ=0");
                return true;
            case "PROT" when _isEncrypted:
                bool isPrivate = argument.Equals("P", StringComparison.OrdinalIgnoreCase);
                if (!isPrivate && (RequiresEncryption || !argument.Equals("C", StringComparison.OrdinalIgnoreCase)))
                {
                    Reply(534, "Only PROT P");
                    return true;
                }

                _encryptsData = isPrivate;
                Reply(200, "OK");
                return true;
            case "USER":
                if (RequiresEncryption && !_isEncrypted)
                {
                    Reply(530, "Encrypt the connection first: AUTH TLS");
                    return true;
                }

                (_name, _identity) = (argument, null);
                Reply(331, "Password, please");
                return true;
            case "PASS":
                LogIn(argument);
                return true;
            case "FEAT":
                Write("211-Features\r\n AUTH TLS\r\n PBSZ\r\n PROT\r\n EPSV\r\n MLST type*;size*;perm*;\r\n REST STREAM\r\n SIZE\r\n UTF8\r\n211 End\r\n");
                return true;
            case "OPTS":
                Reply(argument.StartsWith("UTF8", StringComparison.OrdinalIgnoreCase) ? 200 : 501, "UTF-8 is always on");
                return true;
            case "SYST":
                Reply(215, "UNIX Type: L8");
                return true;
            case "NOOP" or "CLNT":
                Reply(200, "OK");
                return true;
            default:
                return false;
        }
    }

    private void LogIn(string password)
    {
        if (_name is not { } name || _identity is not null)
        {
            Reply(503, "The name comes first");
            return;
        }

        _name = null;
        if (runtime.Remote.SignIn(RemoteProtocol.Ftp, address, name, password) is not { } account)
        {
            Reply(530, "This was refused");
            return;
        }

        _identity = account.Identity;
        _directory = account.HomeDirectory;
        _connection = runtime.Remote.Add(RemoteProtocol.Ftp, address, account.Name, () => _isClosing = true);
        Reply(230, "Welcome");
    }

    private bool TryExecute(string command, string argument)
    {
        // Rights may have been taken away since the last command.
        Identity identity = _identity = runtime.System.Users.Find(_identity!.Name) is { IsDisabled: false } account
            ? account.Identity
            : throw new OperationCanceledException();
        SailPath? renamed = _renamed;
        long offset = _offset;
        _renamed = null;

        // Between the place to begin at and the transfer itself clients may open the second connection.
        _offset = command is "PASV" or "EPSV" or "TYPE" ? _offset : 0;
        switch (command)
        {
            case "PWD" or "XPWD":
                Reply(257, $"\"{_directory.Value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"");
                return true;
            case "CWD" or "XCWD":
                _directory = Files.Enter(identity, Resolve(argument));
                Reply(250, "OK");
                return true;
            case "CDUP" or "XCUP":
                _directory = Files.Enter(identity, _directory.Parent);
                Reply(250, "OK");
                return true;
            case "TYPE" or "MODE" or "STRU":
                // Files are always sent as they are. A client that asks for text gets the same bytes.
                bool isKnown = argument.ToUpperInvariant() is ['I' or 'A' or 'L', ..] or "S" or "F";
                Reply(isKnown ? 200 : 504, isKnown ? "OK" : "Not supported");
                return true;
            case "PASV":
                OpenPassive(isExtended: false);
                return true;
            case "EPSV":
                OpenPassive(isExtended: true);
                return true;
            case "LIST" or "NLST" or "MLSD":
                List(identity, command, argument);
                return true;
            case "MLST":
                FileEntry entry = Files.GetEntry(identity, Resolve(argument));
                Write($"250-Listing\r\n {FtpListing.Describe(entry)}\r\n250 End\r\n");
                return true;
            case "SIZE":
                FileEntry file = Files.GetEntry(identity, Resolve(argument));
                Reply(file.IsDirectory ? 550 : 213, file.IsDirectory ? "This is a directory" : file.Size.ToString(CultureInfo.InvariantCulture));
                return true;
            case "REST":
                bool isNumber = long.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out _offset);
                Reply(isNumber ? 350 : 501, isNumber ? "OK" : "This is no number");
                return true;
            case "RETR":
                Send(identity, Resolve(argument), offset);
                return true;
            case "STOR" or "APPE":
                Receive(identity, Resolve(argument), offset, isAppended: command == "APPE");
                return true;
            case "DELE" or "RMD" or "XRMD":
                Delete(identity, Resolve(argument), isDirectory: command != "DELE");
                return true;
            case "MKD" or "XMKD":
                SailPath created = Resolve(argument);
                Files.CreateDirectory(identity, created);
                Reply(257, $"\"{created.Value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"");
                return true;
            case "RNFR":
                _renamed = Files.GetEntry(identity, Resolve(argument)).Path;
                Reply(350, "And the new name?");
                return true;
            case "RNTO" when renamed is not null:
                runtime.System.Transfers.Move(identity, renamed, Resolve(argument));
                Reply(250, "OK");
                return true;
            case "RNTO":
                Reply(503, "The old name comes first");
                return true;
            default:
                return false;
        }
    }

    private SailPath Resolve(string path) => path.Length == 0 ? _directory : SailPath.Parse(path, _directory);

    private void Delete(Identity identity, SailPath path, bool isDirectory)
    {
        FileEntry entry = Files.GetEntry(identity, path);
        if (entry.IsDirectory != isDirectory)
        {
            throw new IOException(isDirectory ? "This is a file." : "This is a directory.");
        }

        // As everywhere with FTP: programs delete the contents themselves, so a full directory is a mistake.
        if (isDirectory && Files.List(identity, path).Count > 0)
        {
            throw new IOException("The directory is not empty.");
        }

        Files.Delete(identity, path);
        Reply(250, "OK");
    }

    private void OpenPassive(bool isExtended)
    {
        _data?.Stop();
        (_data, int port) = FtpDataPorts.Open();
        if (isExtended)
        {
            Reply(229, $"Entering extended passive mode (|||{port}|)");
            return;
        }

        IPAddress own = runtime.NetworkControl.GetStatus().Address ?? IPAddress.Loopback;
        Reply(227, $"Entering passive mode ({own.ToString().Replace('.', ',')},{port >> 8},{port & 255})");
    }

    private void List(Identity identity, string command, string argument)
    {
        // Some clients ask as if this was the command of a shell.
        string path = command == "MLSD" ? argument : string.Join(' ', argument.Split(' ').SkipWhile(static part => part.StartsWith('-')));
        SailPath target = Resolve(path);
        FileEntry shown = Files.GetEntry(identity, target);
        bool showsHidden = command == "MLSD" || argument.Contains("-a", StringComparison.Ordinal) || argument.StartsWith("-la", StringComparison.Ordinal);
        IEnumerable<FileEntry> entries = shown.IsDirectory ? Files.List(identity, target).Where(entry => showsHidden || !entry.IsHidden) : [shown];
        string text = string.Concat(entries.Select(entry => (command switch
        {
            "LIST" => FtpListing.Format(entry),
            "NLST" => entry.Name,
            _ => FtpListing.Describe(entry),
        }) + "\r\n"));
        Transfer(stream => stream.Write(Encoding.UTF8.GetBytes(text)));
    }

    private void Send(Identity identity, SailPath path, long offset)
    {
        // An error should come before a connection is opened for it.
        FileEntry entry = Files.GetEntry(identity, path);
        if (entry.IsDirectory)
        {
            throw new IOException("This is a directory.");
        }

        Transfer(stream => Files.ReadInPieces(identity, entry.Path, offset, piece =>
        {
            ThrowIfClosing();
            stream.Write(piece);
        }));
    }

    private void Receive(Identity identity, SailPath path, long offset, bool isAppended)
    {
        Files.RequireWritable(identity, path);
        SailPath part = FtpServer.Uploads.Combine(Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
        DiskStore store = runtime.System.Store;
        try
        {
            store.WriteDirectly(part, []);

            // What is there already stays the beginning.
            if (isAppended || offset > 0)
            {
                long left = isAppended ? long.MaxValue : offset;
                Files.ReadInPieces(identity, path, 0, piece =>
                {
                    ReadOnlySpan<byte> wanted = piece[..(int)Math.Min(piece.Length, left)];
                    if (wanted.Length > 0)
                    {
                        Append(part, wanted);
                    }

                    left -= wanted.Length;
                });
                if (left > 0 && !isAppended)
                {
                    throw new IOException("The file is shorter than that.");
                }
            }

            Transfer(
                stream => Receive(stream, part),
                () => Files.Replace(identity, part, path));
        }
        finally
        {
            lock (store.SyncRoot)
            {
                if (store.FileExists(part))
                {
                    store.DeleteFile(part);
                }
            }
        }
    }

    private void Receive(Stream stream, SailPath part)
    {
        byte[] piece = new byte[PieceSize];
        int filled = 0;
        while (true)
        {
            ThrowIfClosing();
            int count = stream.Read(piece, filled, Math.Min(32 * 1024, piece.Length - filled));
            filled += count;
            if (filled > 0 && (count == 0 || piece.Length - filled < 1024))
            {
                Append(part, piece.AsSpan(0, filled));
                filled = 0;
            }

            if (count == 0)
            {
                if (stream is SecureServerStream { WasCutOff: true })
                {
                    throw new IOException("The end is missing.", new SocketException((int)SocketError.ConnectionReset));
                }

                return;
            }
        }
    }

    private void Append(SailPath part, ReadOnlySpan<byte> piece)
    {
        lock (runtime.System.Store.SyncRoot)
        {
            ulong wanted = (ulong)(piece.Length + SpareSpace);
            if (runtime.Space.GetFree(wanted) < wanted)
            {
                throw new IOException("There is not enough room on the disk.");
            }

            runtime.System.Store.Append(part, piece);
        }
    }

    /// <summary>Opens the second connection, which carries contents, and says how it went.</summary>
    /// <param name="work">Sends or receives.</param>
    /// <param name="complete">Done after everything has arrived.</param>
    private void Transfer(Action<Stream> work, Action? complete = null)
    {
        if (_data is not { } listener)
        {
            Reply(425, "Use EPSV or PASV first");
            return;
        }

        _data = null;
        try
        {
            if (RequiresEncryption && !_encryptsData)
            {
                Reply(521, "Encrypt the contents too: PROT P");
                return;
            }

            Reply(150, "Here it comes");
            using Socket? data = Accept(listener);
            if (data is null)
            {
                Reply(425, "Nobody came");
                return;
            }

            data.SendTimeout = data.ReceiveTimeout = TimeoutMilliseconds;
            using (Stream stream = _encryptsData
                ? SecureServerStream.Accept(data, runtime.Certificate.Get(), TimeoutMilliseconds)
                : new NetworkStream(data, ownsSocket: false) { ReadTimeout = TimeoutMilliseconds, WriteTimeout = TimeoutMilliseconds })
            {
                work(stream);
            }

            data.Close();
            complete?.Invoke();
            Reply(226, "Done");
        }
        catch (Exception exception) when (exception is SocketException or IOException { InnerException: not null } or global::System.Security.Authentication.AuthenticationException)
        {
            // Only what went wrong with the connection: neither the name of the file nor what is in it.
            Exception cause = exception.GetBaseException();
            runtime.System.Log.Write(EventLevel.Warning, Identity.SystemName, $"FTP transfer cut off: {exception.Message} {cause.GetType().Name}: {cause.Message}");
            Reply(426, "The connection for the contents was cut off");
        }
        finally
        {
            listener.Stop();
        }
    }

    private Socket? Accept(TcpListener listener)
    {
        long end = Environment.TickCount64 + TimeoutMilliseconds;
        while (Environment.TickCount64 < end)
        {
            ThrowIfClosing();
            if (!listener.Pending())
            {
                Thread.Sleep(5);
                continue;
            }

            Socket accepted = listener.AcceptSocket();
            if (accepted.RemoteEndPoint is IPEndPoint { Address: { } from } && from.ToString() == address.ToString())
            {
                return accepted;
            }

            // Somebody else tries to take the file away.
            accepted.Close();
        }

        return null;
    }

    private void ThrowIfClosing()
    {
        if (process.IsCancelled || _isClosing)
        {
            throw new OperationCanceledException();
        }
    }

    private void Reply(int code, string text) => Write(string.Create(CultureInfo.InvariantCulture, $"{code} {text}\r\n"));

    private void Write(string text)
    {
        _stream.Write(Encoding.UTF8.GetBytes(text));
        _stream.Flush();
    }

    /// <returns><see langword="null"/> when the client has gone or the connection should end.</returns>
    private string? ReadLine()
    {
        var line = new List<byte>();
        long lastByte = Environment.TickCount64;
        while (true)
        {
            if (_start == _end)
            {
                // Waiting here keeps the thread free to notice that the connection should end.
                while (!HasInput())
                {
                    if (process.IsCancelled || _isClosing || Environment.TickCount64 - lastByte > runtime.Remote.IdleTime.TotalMilliseconds)
                    {
                        return null;
                    }

                    Thread.Sleep(10);
                }

                _start = 0;
                _end = _stream.Read(_buffer, 0, _buffer.Length);
                lastByte = Environment.TickCount64;
                if (_end <= 0)
                {
                    return null;
                }
            }

            byte value = _buffer[_start++];
            if (value == '\n')
            {
                return Encoding.UTF8.GetString([.. line]).TrimEnd('\r');
            }

            if (line.Count >= MaximumLine)
            {
                return null;
            }

            line.Add(value);
        }
    }

    private bool HasInput() => _stream is SecureServerStream { HasInput: true } || socket.Available > 0 || socket.Poll(0, SelectMode.SelectRead) || !socket.Connected;
}
