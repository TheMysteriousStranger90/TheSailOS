using System.Runtime.InteropServices;
using Cosmos.Kernel.HAL.Devices.Audio;
using Cosmos.Kernel.System.Audio;
using TheSailOS.Core.Sound;

namespace TheSailOS.Kernel.Hardware;

/// <summary>
/// The sound cards. <see cref="AudioPlayer"/> plays on the thread that calls it, so the threads are our own:
/// <see cref="AudioPlayback"/> would make a new one for each sound, whose stack is never freed.
/// </summary>
internal sealed class SoundCard : ISoundOutput
{
    private volatile AudioPlayer? _player;

    public IReadOnlyList<string> Cards => [.. GetDevices().Select(static device => device.NodePath ?? device.Name)];

    public bool IsPlaying => _player is not null;

    public bool TryStart(ISoundSource source, int card, Action<Action> run)
    {
        AudioDevice[] devices = [.. GetDevices()];
        if (_player is not null || devices.Length == 0)
        {
            return false;
        }

        var player = new AudioPlayer(devices[card < devices.Length ? card : 0]);
        _player = player;
        try
        {
            run(() =>
            {
                Play(player, new SourceStream(source));
                _player = null;
            });
        }
        catch (InvalidOperationException)
        {
            _player = null;
            throw;
        }

        return true;
    }

    public void StopPlaying() => _player?.RequestStop();

    private static IEnumerable<AudioDevice> GetDevices()
    {
        for (int i = 0; i < AudioManager.Count; i++)
        {
            if (AudioManager.TryGet(i, out AudioDevice? device))
            {
                yield return device;
            }
        }
    }

    private static void Play(AudioPlayer player, SourceStream stream)
    {
        try
        {
            player.Play(stream);
        }
#pragma warning disable CA1031 // Whatever is wrong with the sound or the card, the next sound must be able to play.
        catch (Exception exception) when (exception is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            SerialLog.WriteLine($"sound failed: {exception.GetType().Name}");
        }
    }

    private sealed class SourceStream(ISoundSource source) : AudioStream
    {
        private bool _isDepleted;

        public override AudioFormat Format => AudioFormat.Stereo16;

        public override uint SampleRate => (uint)source.SampleRate;

        public override bool Depleted => _isDepleted;

        public override int Read(Span<byte> destination)
        {
            int count = source.Read(MemoryMarshal.Cast<byte, short>(destination));
            _isDepleted = count == 0;
            return count * sizeof(short);
        }
    }
}
