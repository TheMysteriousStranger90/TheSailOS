using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class PlayAudioCommand(FileService files, SoundPlayer player) : IShellCommand
{
    /// <summary>The whole file is held in memory while it plays.</summary>
    private const long MaximumFileSize = 64 * 1024 * 1024;

    public string Name => "playaudio";

    public IReadOnlyList<string> OtherNames => ["play"];

    public string Summary => "Plays a WAV file while you go on working";

    public string Usage => "playaudio [-w wait for the end] <file>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "w", "", out CommandOptions? options) || options.Operands.Count != 1)
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        SailPath path = session.Resolve(options.Operands[0]);
        if (files.GetEntry(session.Identity, path).Size > MaximumFileSize)
        {
            throw new IOException($"the file is larger than {MaximumFileSize / (1024 * 1024)} MiB");
        }

        WaveSource source = WaveSource.Parse(files.ReadAllBytes(session.Identity, path));
        if (!player.Play(source))
        {
            context.Error.WriteLine($"{Name}: there is no sound card, or it is busy");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"Playing {TimeText.Format(source.Duration)} at {source.SampleRate} Hz, volume {player.Volume}. 'stopaudio' ends it.");
        try
        {
            while (options.Has('w') && player.IsPlaying)
            {
                context.Terminal.ThrowIfInterrupted();
                Thread.Sleep(20);
            }
        }
        catch (OperationCanceledException)
        {
            player.Stop();
            throw;
        }

        return ExitCode.Success;
    }
}
