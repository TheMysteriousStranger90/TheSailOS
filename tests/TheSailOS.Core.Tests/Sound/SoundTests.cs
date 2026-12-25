using System.Buffers.Binary;
using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Sound;

public sealed class SoundTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void WaveSource_16BitStereo_IsPassedOnUnchanged()
    {
        byte[] file = Wave(channels: 2, bits: 16, rate: 44100, 1, 2, 0xFF, 0x7F, 0, 0x80, 5, 0);

        Assert.Equal([0x0201, 0x7FFF, -32768, 5], ReadAll(file, out int rate));
        Assert.Equal(44100, rate);
    }

    [Fact]
    public void WaveSource_OtherDepthsAndMono_AreConverted()
    {
        Assert.Equal([0, 0, 32512, 32512, -32768, -32768], ReadAll(Wave(1, 8, 48000, 128, 255, 0), out _));
        Assert.Equal([0x0302, 0x0605], ReadAll(Wave(2, 24, 48000, 1, 2, 3, 4, 5, 6), out _));
        Assert.Equal([0x0403, 0x0403], ReadAll(Wave(1, 32, 48000, 1, 2, 3, 4), out _));
    }

    [Fact]
    public void WaveSource_UnknownRate_KeepsTheDuration()
    {
        byte[] second = new byte[2 * 24000];
        WaveSource source = WaveSource.Parse(Wave(1, 16, 24000, second));

        Assert.Equal(48000, source.SampleRate);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Duration);
        Assert.Equal(2 * 48000, ReadAll(source).Length);
    }

    [Fact]
    public void WaveSource_DamagedFile_ThrowsButNeverReadsOutside()
    {
        byte[] file = Wave(2, 16, 48000, 1, 2, 3, 4);
        for (int length = 0; length < file.Length; length++)
        {
            try
            {
                ReadAll(WaveSource.Parse(file[..length]));
            }
            catch (InvalidDataException)
            {
                // Expected for most lengths.
            }
        }

        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(16), uint.MaxValue);
        Assert.Throws<InvalidDataException>(() => WaveSource.Parse(file));
    }

    [Theory]
    [InlineData(100, 10000)]
    [InlineData(50, 2500)]
    [InlineData(0, 0)]
    public void Volume_ScalesTheSamplesAndIsKept(int volume, int expected)
    {
        _shell.Execute($"volume {volume}");
        _shell.Runtime.Sound.Play(WaveSource.Parse(Wave(1, 16, 48000, 0x10, 0x27)));

        Assert.Equal([(short)expected, (short)expected], _shell.Sound.PlayAll());
        Assert.Equal(volume, new SoundPlayer(new FakeSound(), _shell.Volume.Reopen().Settings).Volume);
    }

    [Fact]
    public void Commands_PlayStopAndRefuse()
    {
        File.WriteAllBytes(_shell.Volume.Directory + "/Home/anna/a.wav", Wave(2, 16, 48000, new byte[4000]));
        _shell.Execute("echo text > b.wav");

        Assert.Equal(ExitCode.Success, _shell.Execute("playaudio a.wav"));
        Assert.True(_shell.Sound.IsPlaying);
        Assert.Equal(ExitCode.Failure, _shell.Execute("beep"));
        Assert.Equal(ExitCode.Success, _shell.Execute("playaudio a.wav"));
        Assert.Equal(ExitCode.Success, _shell.Execute("stopaudio; volume +10; volume -5"));
        Assert.False(_shell.Sound.IsPlaying);
        Assert.Equal("Volume: 70\nVolume: 65\n", _shell.Output);
        Assert.Equal(ExitCode.Failure, _shell.Execute("playaudio b.wav"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("volume 101"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("beep 5"));
        _shell.Sound.IsAvailable = false;
        Assert.Equal(ExitCode.Failure, _shell.Execute("playaudio a.wav"));
    }

    [Fact]
    public void Beep_StartsAndEndsSilently()
    {
        _shell.Runtime.Sound.Volume = 100;
        _shell.Runtime.Sound.Beep(1000, 100);

        short[] samples = _shell.Sound.PlayAll();

        Assert.Equal(2 * 4800, samples.Length);
        Assert.InRange(samples[0], -200, 200);
        Assert.InRange(samples[^1], -200, 200);
        Assert.InRange(samples.Max(), 16000, 16384);
    }

    private static short[] ReadAll(byte[] file, out int rate)
    {
        WaveSource source = WaveSource.Parse(file);
        rate = source.SampleRate;
        return ReadAll(source);
    }

    private static short[] ReadAll(WaveSource source)
    {
        var card = new FakeSound();
        card.TryStart(source);
        return card.PlayAll();
    }

    /// <summary>A WAV file with a chunk of odd length that players have to skip.</summary>
    private static byte[] Wave(int channels, int bits, int rate, params byte[] data)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write("RIFF"u8);
        writer.Write(0);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(rate);
        writer.Write(rate * channels * bits / 8);
        writer.Write((short)(channels * bits / 8));
        writer.Write((short)bits);
        writer.Write("LIST"u8);
        writer.Write(3);
        writer.Write([1, 2, 3, 0]);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return stream.ToArray();
    }
}
