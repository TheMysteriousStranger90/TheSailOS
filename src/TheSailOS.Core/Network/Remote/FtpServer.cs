using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// The files of the users for other machines. Everybody sees what they may see here too, and the time machine keeps
/// what is overwritten or deleted. By default the connection has to be encrypted (FTPS), because of the password.
/// </summary>
public sealed class FtpServer(SystemRuntime runtime) : RemoteServer(runtime, RemoteProtocol.Ftp, "remote.ftp-port")
{
    public const string EncryptedSetting = "remote.ftp-encrypted";

    /// <summary>Where files wait until they are complete.</summary>
    internal static readonly SailPath Uploads = SailPath.Parse("/System/Uploads");

    public override string Name => "ftp";

    public override string Description => "Gives users their files with FTP";

    protected override void Prepare()
    {
        DiskStore store = Runtime.System.Store;
        lock (store.SyncRoot)
        {
            // What was cut off by the last end of the system.
            if (store.DirectoryExists(Uploads))
            {
                store.DeleteDirectory(Uploads);
            }

            store.CreateDirectory(Uploads);
        }
    }

    protected override void Serve(SailProcess process, Socket socket, IPAddress address)
    {
        using var session = new FtpSession(Runtime, process, socket, address);
        session.Run();
    }
}
