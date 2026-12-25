using System.Runtime.InteropServices;
using Cosmos.Kernel.HAL.Devices.Audio;
using Cosmos.Kernel.System.Audio;
using TheSailOS.Core.Sound;

namespace TheSailOS.Kernel.Hardware;

/// <summary>The first sound card. Cosmos plays on a thread of its own.</summary>
internal sealed class SoundCard : ISoundOutput
{
    private volatile AudioPlayback? _playback;

    public bool IsAvailable => AudioManager.Primary is not null;

    public bool IsPlaying => _playback is { IsPlaying: true };

    public bool TryStart(ISoundSource source)
    {
        if (!AudioManager.TryStartPlayback(new SourceStream(source), null, out AudioPlayback? playback))
        {
            return false;
        }

        _playback = playback;
        return true;
    }

    public void StopPlaying() => _playback?.Stop();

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
