using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Network.Remote;

public sealed class FtpTests
{
    [Fact]
    public void Ftp_WithoutEncryption_AsksForItBeforeThePassword()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp);
        using var client = new Client(harness.Port);

        Assert.StartsWith("220", client.ReadReply(), StringComparison.Ordinal);
        Assert.StartsWith("530", client.Ask("USER anna"), StringComparison.Ordinal);
        Assert.StartsWith("503", client.Ask("PASS " + TemporarySystem.AnnaPassword), StringComparison.Ordinal);
        Assert.StartsWith("530", client.Ask("LIST"), StringComparison.Ordinal);
        Assert.Empty(harness.Access.Attempts);
    }

    [Fact]
    public void Ftp_Encrypted_SendsAndReceivesFiles()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp);
        using var client = new Client(harness.Port);
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: true);
        Assert.Equal(harness.Shell.Runtime.Certificate.Fingerprint!.Replace(":", "", StringComparison.Ordinal), client.Fingerprint);

        byte[] file = new byte[700_000];
        new Random(2).NextBytes(file);
        Assert.StartsWith("226", client.Send("STOR boat.bin", file), StringComparison.Ordinal);
        Assert.Equal(file, client.Receive("RETR boat.bin"));
        Assert.Equal("213 700000", client.Ask("SIZE boat.bin"));
        Assert.Equal(file[600_000..], client.Ask("REST 600000").StartsWith("350", StringComparison.Ordinal) ? client.Receive("RETR boat.bin") : []);

        string list = Encoding.UTF8.GetString(client.Receive("LIST"));
        Assert.Contains("boat.bin\r\n", list, StringComparison.Ordinal);
        Assert.Contains("anna", list, StringComparison.Ordinal);
        Assert.Contains("type=file;size=700000;", Encoding.UTF8.GetString(client.Receive("MLSD")), StringComparison.Ordinal);
        Assert.Empty(harness.Shell.System.Store.GetNames(SailPath.Parse("/System/Uploads")));
        Assert.Equal("anna", harness.Shell.System.Files.GetEntry(harness.Shell.Session!.Identity, SailPath.Parse("/Home/anna/boat.bin")).Ownership.Owner);
    }

    /// <summary>curl sends the end of the handshake, a small file and its goodbye at once.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(40_000)]
    public void Ftp_EverythingInOnePiece_Arrives(int length)
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp);
        using var client = new Client(harness.Port) { SendsAtOnce = true };
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: true);
        byte[] file = new byte[length];
        new Random(3).NextBytes(file);

        Assert.StartsWith("226", client.Send("STOR small.bin", file), StringComparison.Ordinal);
        Assert.Equal(file, client.Receive("RETR small.bin"));
    }

    /// <summary>What arrived before the cut must not look like the whole file.</summary>
    [Fact]
    public void Ftp_ConnectionIsCutOff_KeepsTheOldFile()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp);
        using var client = new Client(harness.Port);
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: true);
        Assert.StartsWith("226", client.Send("STOR boat.bin", [1, 2, 3]), StringComparison.Ordinal);

        Assert.StartsWith("426", client.Send("STOR boat.bin", new byte[50_000], isCutOff: true), StringComparison.Ordinal);

        Assert.Equal([1, 2, 3], client.Receive("RETR boat.bin"));
        Assert.Empty(harness.Shell.System.Store.GetNames(SailPath.Parse("/System/Uploads")));
    }

    [Fact]
    public void Ftp_Overwritten_CanBeUndone()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp);
        using var client = new Client(harness.Port);
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: true);
        client.Send("STOR letter.txt", "first"u8.ToArray());
        client.Send("STOR letter.txt", "second"u8.ToArray());
        client.Send("APPE letter.txt", " and third"u8.ToArray());
        Assert.Equal("second and third"u8.ToArray(), client.Receive("RETR letter.txt"));

        harness.Shell.LogInAs("anna");
        Assert.Equal(0, harness.Shell.Execute("undo; undo; cat letter.txt"));
        Assert.EndsWith("first\n", harness.Shell.Output.TrimEnd('\n') + "\n", StringComparison.Ordinal);

        Assert.StartsWith("250", client.Ask("DELE letter.txt"), StringComparison.Ordinal);
        Assert.Equal(0, harness.Shell.Execute("undo; cat letter.txt"));
    }

    [Fact]
    public void Ftp_ForeignFiles_AreDenied()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp, (FtpServer.EncryptedSetting, 0));
        using var client = new Client(harness.Port);
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: false);

        Assert.Equal("257 \"/Home/anna\"", client.Ask("PWD"));
        Assert.StartsWith("550", client.Ask("CWD /System"), StringComparison.Ordinal);
        Assert.StartsWith("550", client.Ask("SIZE /System/users.db"), StringComparison.Ordinal);
        Assert.StartsWith("550", client.Ask("SIZE ../../System/server.pem"), StringComparison.Ordinal);
        Assert.StartsWith("550", client.Ask("DELE /Home/root/x"), StringComparison.Ordinal);
        client.Ask("EPSV");
        Assert.StartsWith("550", client.Ask("STOR /System/x"), StringComparison.Ordinal);
        Assert.StartsWith("502", client.Ask("SITE EXEC ls"), StringComparison.Ordinal);
        Assert.StartsWith("502", client.Ask("PORT 127,0,0,1,1,1"), StringComparison.Ordinal);

        Assert.StartsWith("257", client.Ask("MKD ships"), StringComparison.Ordinal);
        Assert.StartsWith("250", client.Ask("CWD ships"), StringComparison.Ordinal);
        Assert.StartsWith("226", client.Send("STOR a", [1]), StringComparison.Ordinal);
        Assert.StartsWith("350", client.Ask("RNFR a"), StringComparison.Ordinal);
        Assert.StartsWith("250", client.Ask("RNTO b"), StringComparison.Ordinal);
        client.Ask("CDUP");
        Assert.StartsWith("550", client.Ask("RMD ships"), StringComparison.Ordinal);
        Assert.StartsWith("250", client.Ask("DELE ships/b"), StringComparison.Ordinal);
        Assert.StartsWith("250", client.Ask("RMD ships"), StringComparison.Ordinal);
    }

    [Fact]
    public void Ftp_UserIsDisabledMeanwhile_LosesTheConnection()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Ftp, (FtpServer.EncryptedSetting, 0));
        using var client = new Client(harness.Port);
        client.LogIn("anna", TemporarySystem.AnnaPassword, isEncrypted: false);

        harness.Shell.System.Users.Update(harness.Shell.System.Users.Get("anna") with { IsDisabled = true });

        Assert.Equal("", client.Ask("PWD"));
        RemoteHarness.Wait(() => harness.Access.Connections.Count == 0);
    }

    /// <summary>Speaks FTP as programs do, always with EPSV.</summary>
    private sealed class Client : IDisposable
    {
        private readonly TcpClient _tcp;
        private Stream _stream;
        private StreamReader _reader;
        private bool _isEncrypted;

        public Client(int port)
        {
            _tcp = new TcpClient("127.0.0.1", port);
            _stream = _tcp.GetStream();
            _stream.ReadTimeout = 15_000;
            _reader = new StreamReader(_stream);
        }

        public string? Fingerprint { get; private set; }

        public bool SendsAtOnce { get; init; }

        public void LogIn(string name, string password, bool isEncrypted)
        {
            Assert.StartsWith("220", ReadReply(), StringComparison.Ordinal);
            if (isEncrypted)
            {
                Assert.StartsWith("234", Ask("AUTH TLS"), StringComparison.Ordinal);
                _stream = Encrypt(SendsAtOnce ? new HeldStream(_tcp.GetStream()) : _tcp.GetStream());
                _reader = new StreamReader(_stream);
                _isEncrypted = true;
                Ask("PBSZ 0");
                Assert.StartsWith("200", Ask("PROT P"), StringComparison.Ordinal);
            }

            Assert.StartsWith("331", Ask("USER " + name), StringComparison.Ordinal);
            Assert.StartsWith("230", Ask("PASS " + password), StringComparison.Ordinal);
        }

        public string Ask(string line)
        {
            _stream.Write(Encoding.UTF8.GetBytes(line + "\r\n"));
            _stream.Flush();
            return ReadReply();
        }

        public string ReadReply()
        {
            try
            {
                string? line = _reader.ReadLine();
                while (line is not null && (line.Length < 4 || line[3] != ' ' || !char.IsAsciiDigit(line[0])))
                {
                    line = _reader.ReadLine();
                }

                return line ?? "";
            }
            catch (IOException)
            {
                return "";
            }
        }

        public string Send(string line, byte[] contents, bool isCutOff = false)
        {
            using TcpClient data = OpenData();
            Assert.StartsWith("150", Ask(line), StringComparison.Ordinal);
            Stream inner = SendsAtOnce ? new HeldStream(data.GetStream()) : data.GetStream();
            using (Stream stream = _isEncrypted ? Encrypt(inner) : inner)
            {
                stream.Write(contents);
                if (isCutOff)
                {
                    // Closes with a reset, and without the goodbye of TLS.
                    data.Client.Close(0);
                    return ReadReply();
                }

                (stream as SslStream)?.ShutdownAsync().GetAwaiter().GetResult();
            }

            data.Close();
            return ReadReply();
        }

        public byte[] Receive(string line)
        {
            using TcpClient data = OpenData();
            Assert.StartsWith("150", Ask(line), StringComparison.Ordinal);
            using Stream stream = _isEncrypted ? Encrypt(data.GetStream()) : data.GetStream();
            using var contents = new MemoryStream();
            stream.CopyTo(contents);
            Assert.StartsWith("226", ReadReply(), StringComparison.Ordinal);
            return contents.ToArray();
        }

        public void Dispose() => _tcp.Dispose();

        private TcpClient OpenData()
        {
            string reply = Ask("EPSV");
            Assert.StartsWith("229", reply, StringComparison.Ordinal);
            return new TcpClient("127.0.0.1", int.Parse(reply.Split('|')[3], System.Globalization.CultureInfo.InvariantCulture));
        }

        private SslStream Encrypt(Stream stream)
        {
            // Nobody has signed the certificate, so its fingerprint is what counts.
#pragma warning disable CA5359
            var secure = new SslStream(stream, leaveInnerStreamOpen: false, (_, certificate, _, _) =>
            {
                Fingerprint = certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
                return true;
            });
#pragma warning restore CA5359
            secure.AuthenticateAsClient("thesailos.local");
            return secure;
        }
    }
}
