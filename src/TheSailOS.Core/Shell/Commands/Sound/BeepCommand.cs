using System.Globalization;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class BeepCommand(SoundPlayer player, FileService files) : IShellCommand
{
    public string Name => "beep";

    public string Summary => "Plays a tone, or writes it into a WAV file";

    public string Usage => "beep [frequency from 37 to 20000 Hz] [milliseconds up to 10000] [-o file]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int frequency = 800, milliseconds = 200;
        if (!CommandOptions.TryParse(context.Arguments, "", "o", out CommandOptions? options))
        {
            return ExitCode.InvalidUsage;
        }

        IReadOnlyList<string> arguments = options.Operands;
        if (arguments.Count > 2
            || (arguments.Count > 0 && !TryParse(arguments[0], 37, 20_000, out frequency))
            || (arguments.Count > 1 && !TryParse(arguments[1], 1, 10_000, out milliseconds)))
        {
            return ExitCode.InvalidUsage;
        }

        if (options.Get('o') is { } file)
        {
            files.WriteAllBytes(context.Session.Identity, context.Session.Resolve(file), WaveFile.Create(new ToneSource(frequency, milliseconds)));
            return ExitCode.Success;
        }

        if (!player.Beep(frequency, milliseconds))
        {
            context.Error.WriteLine($"{Name}: there is no sound card");
            return ExitCode.Failure;
        }

        // Music may go on much longer.
        long end = Environment.TickCount64 + milliseconds;
        while (player.IsPlaying && Environment.TickCount64 < end)
        {
            context.Terminal.ThrowIfInterrupted();
            Thread.Sleep(10);
        }

        return ExitCode.Success;
    }

    private static bool TryParse(string text, int minimum, int maximum, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum;
}
