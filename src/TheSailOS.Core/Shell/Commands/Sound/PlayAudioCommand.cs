using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class PlayAudioCommand(FileService files, SoundPlayer player) : IShellCommand
{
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
        WaveSource source = player.Open(files, session.Identity, session.Resolve(options.Operands[0]));
        if (!player.Play(source))
        {
            context.Error.WriteLine($"{Name}: there is no sound card");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"Playing {TimeText.Format(source.Duration)} at {source.SampleRate} Hz, volume {player.Volume}. 'stopaudio' ends it.");
        try
        {
            while (options.Has('w') && player.Current == source)
            {
                context.Terminal.ThrowIfInterrupted();
                Thread.Sleep(20);
            }
        }
        catch (OperationCanceledException)
        {
            player.Stop(source);
            throw;
        }

        return ExitCode.Success;
    }
}
