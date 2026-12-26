using System.Text;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Network.Remote.Screen;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

public sealed class WebSocketChannelTests
{
    [Fact]
    public void GetProof_ExampleOfTheStandard_IsTheSame() =>
        Assert.Equal("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", WebSocketChannel.GetProof("dGhlIHNhbXBsZSBub25jZQ=="));

    [Fact]
    public void Read_PartsWithASignOfLifeBetween_BecomeOneMessage()
    {
        (WebSocketChannel channel, TwoWayStream stream) = Open([0x02, 0x82, 0, 0, 0, 0, 1, 2, 0x89, 0x81, 1, 1, 1, 1, 8, 0x80, 0x81, 7, 0, 0, 0, 4]);

        Assert.Equal(0, channel.Read()!.Value.Length);
        Assert.Equal(0, channel.Read()!.Value.Length);
        Assert.Equal([1, 2, 3], channel.Read()!.Value.ToArray());
        Assert.Equal([0x8A, 1, 9], stream.Written.ToArray()[^3..]);
    }

    [Fact]
    public void Read_Goodbye_IsAnsweredAndEnds()
    {
        (WebSocketChannel channel, TwoWayStream stream) = Open([0x88, 0x82, 0, 0, 0, 0, 3, 0xE8]);

        Assert.Null(channel.Read());
        Assert.Equal([0x88, 2, 3, 0xE8], stream.Written.ToArray()[^4..]);
    }

    [Theory]
    [InlineData(new byte[] { 0x82, 0x01, 5 })] // not masked
    [InlineData(new byte[] { 0xC2, 0x81, 0, 0, 0, 0, 5 })] // an extension nobody agreed on
    [InlineData(new byte[] { 0x80, 0x81, 0, 0, 0, 0, 5 })] // goes on without a beginning
    [InlineData(new byte[] { 0x09, 0x80, 0, 0, 0, 0 })] // a sign of life in parts
    [InlineData(new byte[] { 0x82, 0xFF, 0x7F, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0 })]
    [InlineData(new byte[] { 0x82, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0 })]
    public void Read_AgainstTheRules_Throws(byte[] bytes) => Assert.Throws<InvalidDataException>(() => Open(bytes).Channel.Read());

    [Theory]
    [InlineData("GET", "h2c", "13", "dGhlIHNhbXBsZSBub25jZQ==")]
    [InlineData("POST", "websocket", "13", "dGhlIHNhbXBsZSBub25jZQ==")]
    [InlineData("GET", "websocket", "8", "dGhlIHNhbXBsZSBub25jZQ==")]
    [InlineData("GET", "websocket", "13", "short")]
    public void Accept_SomethingElse_IsRefused(string method, string upgrade, string version, string key)
    {
        using var stream = new MemoryStream();
        Assert.Null(WebSocketChannel.Accept(stream, CreateRequest(method, upgrade, version, key)));
        Assert.Equal(0, stream.Length);
    }

    private static (WebSocketChannel Channel, TwoWayStream Stream) Open(byte[] input)
    {
        var stream = new TwoWayStream(input);
        return (WebSocketChannel.Accept(stream, CreateRequest("GET", "websocket", "13", "dGhlIHNhbXBsZSBub25jZQ=="))!, stream);
    }

    private static HttpRequest CreateRequest(string method, string upgrade, string version, string key) => HttpRequest.Read(new MemoryStream(Encoding.ASCII.GetBytes(
        $"{method} /screen HTTP/1.1\r\nUpgrade: {upgrade}\r\nSec-WebSocket-Version: {version}\r\nSec-WebSocket-Key: {key}\r\n\r\n")))!;

    /// <summary>What comes in, and separately what goes out.</summary>
    private sealed class TwoWayStream(byte[] input) : MemoryStream(input)
    {
        public MemoryStream Written { get; } = new();

        public override void Write(byte[] buffer, int offset, int count) => Written.Write(buffer, offset, count);
    }
}
