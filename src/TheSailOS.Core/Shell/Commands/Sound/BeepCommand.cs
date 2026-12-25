using System.Globalization;
using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class BeepCommand(SoundPlayer player) : IShellCommand
{
    public string Name => "beep";

    public string Summary => "Plays a tone";

    public string Usage => "beep [frequency from 37 to 20000 Hz] [milliseconds up to 10000]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int frequency = 800, milliseconds = 200;
        IReadOnlyList<string> arguments = context.Arguments;
        if (arguments.Count > 2
            || (arguments.Count > 0 && !TryParse(arguments[0], 37, 20_000, out frequency))
            || (arguments.Count > 1 && !TryParse(arguments[1], 1, 10_000, out milliseconds)))
        {
            return ExitCode.InvalidUsage;
        }

        if (!player.Beep(frequency, milliseconds))
        {
            context.Error.WriteLine($"{Name}: there is no sound card, or it is busy");
            return ExitCode.Failure;
        }

        while (player.IsPlaying)
        {
            context.Terminal.ThrowIfInterrupted();
            Thread.Sleep(10);
        }

        return ExitCode.Success;
    }

    private static bool TryParse(string text, int minimum, int maximum, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum;
}
