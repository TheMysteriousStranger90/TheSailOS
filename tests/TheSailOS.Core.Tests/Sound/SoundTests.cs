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
        Assert.Equal(volume, new SoundPlayer(new FakeSound(), _shell.Volume.Reopen().Settings, _shell.Runtime.Processes).Volume);
    }

    [Fact]
    public void Commands_PlayStopAndRefuse()
    {
        File.WriteAllBytes(_shell.Volume.Directory + "/Home/anna/a.wav", Wave(2, 16, 48000, new byte[4000]));
        _shell.Execute("echo text > b.wav");

        Assert.Equal(ExitCode.Success, _shell.Execute("playaudio a.wav"));
        Assert.True(_shell.Sound.IsPlaying);
        Assert.Equal(ExitCode.Success, _shell.Execute("beep"));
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
    [Fact]
    public void WaveSource_Position_CanBeReadAndSet()
    {
        byte[] data = new byte[2 * 48000];
        data[2 * 24000] = 1;
        WaveSource source = WaveSource.Parse(Wave(1, 16, 48000, data));

        source.Position = TimeSpan.FromSeconds(0.5);
        Assert.Equal(TimeSpan.FromSeconds(0.5), source.Position);
        short[] rest = ReadAll(source);

        Assert.Equal(48000, rest.Length);
        Assert.Equal(1, rest[0]);
        Assert.True(source.IsAtEnd);
        source.Position = TimeSpan.Zero;
        Assert.False(source.IsAtEnd);
    }

    [Fact]
    public void WaveSource_Levels_ShowWhereItIsLoud()
    {
        byte[] data = new byte[2 * 1000];
        for (int i = 500; i < 750; i++)
        {
            data[(2 * i) + 1] = 0x40;
        }

        Assert.Equal([0, 0, 0.5, 0], WaveSource.Parse(Wave(1, 16, 48000, data)).GetLevels(4).Select(level => Math.Round(level, 2)));
    }

    [Fact]
    public void Beep_IntoAFile_CanBePlayed()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute("beep 440 500 -o tone.wav"));
        Assert.Equal(0, _shell.Sound.Started);

        WaveSource source = WaveSource.Parse(File.ReadAllBytes(_shell.Volume.Directory + "/Home/anna/tone.wav"));

        Assert.Equal(TimeSpan.FromSeconds(0.5), source.Duration);
        Assert.Equal(48000, ReadAll(source).Length);
    }

    [Fact]
    public void Ring_OverMusic_IsMixedAndGoesOnAfterIt()
    {
        SoundPlayer player = _shell.Runtime.Sound;
        player.Volume = 100;
        WaveSource music = WaveSource.Parse(Wave(1, 16, 48000, [.. Enumerable.Repeat<byte[]>([0, 0x30], 4800).SelectMany(sample => sample)]));
        player.Play(music);
        Assert.Same(music, player.Current);

        player.Ring();
        Assert.Same(music, player.Current);
        short[] played = _shell.Sound.PlayAll();

        Assert.Equal(2 * 8 * 48000, played.Length);
        Assert.Contains(played, sample => sample > 0x3000);
        Assert.Contains(played[(2 * 5 * 48000)..], sample => sample > 0x3000);
        Assert.Null(player.Current);
    }

    [Fact]
    public void Beep_OverMusic_IsMixedAndTheMusicComesBack()
    {
        SoundPlayer player = _shell.Runtime.Sound;
        player.Volume = 100;
        WaveSource music = WaveSource.Parse(Wave(1, 16, 44100, [.. Enumerable.Repeat<byte[]>([0, 0x20], 44100).SelectMany(static sample => sample)]));
        player.Play(music);

        Assert.True(player.Beep(1000, 100));
        Assert.True(player.Beep(1500, 100));
        Assert.Same(music, player.Current);
        Assert.Equal(1, _shell.Sound.Started);
        short[] played = _shell.Sound.PlayAll();

        Assert.Equal(2 * 44100, played.Length);
        Assert.Contains(played[..8820], static sample => sample > 0x4000);
        Assert.All(played[20_000..], static sample => Assert.Equal(0x2000, sample));
    }

    [Theory]
    [InlineData(50, 0.25)]
    [InlineData(0, 0)]
    public void EffectsVolume_ConcernsTonesOnly(int volume, double expected)
    {
        SoundPlayer player = _shell.Runtime.Sound;
        player.Volume = 100;
        player.EffectsVolume = volume;
        player.Beep(1000, 100);
        Assert.Equal(expected, _shell.Sound.PlayAll().Max() / (0.5 * short.MaxValue), 2);

        player.Ring();
        Assert.InRange(_shell.Sound.PlayAll().Max(), 14000, 15000);
        Assert.Equal(volume, _shell.System.Settings["sound.effects-volume"]);
    }

    [Fact]
    public void Play_NextTrackOfTheSameRate_FollowsWithoutAGap()
    {
        SoundPlayer player = _shell.Runtime.Sound;
        player.Volume = 100;
        WaveSource first = WaveSource.Parse(Wave(1, 16, 48000, [.. Enumerable.Repeat<byte>(1, 9600)]));
        WaveSource second = WaveSource.Parse(Wave(1, 16, 48000, [.. Enumerable.Repeat<byte>(2, 9600)]));

        player.Play(first);
        player.Play(second);

        Assert.Same(second, player.Current);
        Assert.Equal(1, _shell.Sound.Started);
        Assert.All(_shell.Sound.PlayAll(), static sample => Assert.Equal(0x0202, sample));

        // The one that has ended before must not stop the one after it.
        player.Play(second);
        player.Stop(first);
        Assert.Same(second, player.Current);
        player.Play(WaveSource.Parse(Wave(1, 16, 44100, new byte[100])));
        Assert.Equal(3, _shell.Sound.Started);
    }

    [Fact]
    public void Open_LargeFile_IsReadWhileItPlays()
    {
        byte[] data = new byte[5_000_000];
        for (int i = 0; i < data.Length / 2; i++)
        {
            // Never zero, because silence means that the disk was late.
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(2 * i), (short)((i % 30_000) + 1));
        }

        File.WriteAllBytes(_shell.Volume.Directory + "/Home/anna/long.wav", Wave(1, 16, 48000, data));
        WaveSource source = _shell.Runtime.Sound.Open(_shell.System.Files, _shell.Session!.Identity, _shell.Session.Resolve("long.wav"));
        Assert.Equal(TimeSpan.FromSeconds(2_500_000 / 48000.0), source.Duration);

        short[] played = PlayPatiently(source, frames: int.MaxValue);
        Assert.Equal(2 * 2_500_000, played.Length);
        Assert.All(Enumerable.Range(0, 2_500_000), i => Assert.Equal((i % 30_000) + 1, played[2 * i]));

        // Back to the middle, as with a click on the picture.
        source.Position = source.Duration / 2;
        Assert.InRange(PlayPatiently(source, frames: 10)[0], 20_000, 20_002);
        Assert.InRange(source.GetLevels(10).Max(), 0.1, 1);
    }

    [Fact]
    public void Open_FileDisappearsWhileItPlays_Ends()
    {
        string file = _shell.Volume.Directory + "/Home/anna/long.wav";
        File.WriteAllBytes(file, Wave(1, 16, 48000, [.. Enumerable.Repeat<byte>(1, 8_000_000)]));
        WaveSource source = _shell.Runtime.Sound.Open(_shell.System.Files, _shell.Session!.Identity, _shell.Session.Resolve("long.wav"));
        PlayPatiently(source, frames: 1000);

        Assert.True(SpinWait.SpinUntil(() => TryDelete(file), TimeSpan.FromSeconds(30)));

        Assert.InRange(PlayPatiently(source, frames: int.MaxValue).Length, 0, 8_000_000 - 1);
        Assert.True(source.IsAtEnd);
    }

    [Fact]
    public void Card_ChosenWhileMusicPlays_TakesItOver()
    {
        SoundPlayer player = _shell.Runtime.Sound;
        WaveSource music = WaveSource.Parse(Wave(1, 16, 48000, new byte[9600]));
        player.Play(music);
        Assert.Equal(0, _shell.Sound.Card);

        _shell.System.Settings.Set("sound.card", 1);
        Assert.Equal(1, _shell.Sound.Card);
        Assert.Same(music, player.Current);

        // The card was taken out since.
        _shell.System.Settings.Set("sound.card", 7);
        Assert.Equal(0, player.Card);
    }

    private static bool TryDelete(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (IOException)
        {
            // It is just being read.
            return false;
        }
    }

    /// <summary>Leaves out the silence with which a sound waits for the disk. A real card gives it enough time.</summary>
    private static short[] PlayPatiently(WaveSource source, int frames)
    {
        var samples = new List<short>();
        short[] buffer = new short[2048];
        while (samples.Count / 2 < frames && source.Read(buffer) is > 0 and int count)
        {
            if (buffer[0] == 0)
            {
                Thread.Sleep(1);
                continue;
            }

            samples.AddRange(buffer.AsSpan(0, count));
        }

        return [.. samples];
    }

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
