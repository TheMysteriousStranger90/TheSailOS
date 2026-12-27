using System.Globalization;
using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class VolumeCommand(SoundPlayer player) : IShellCommand
{
    public string Name => "volume";

    public string Summary => "Shows or changes the loudness, also while something plays";

    public string Usage => "volume [0 to 100, or +10, or -10]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 1
            && int.TryParse(context.Arguments[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
        {
            bool isChange = context.Arguments[0][0] is '+' or '-';
            player.Volume = isChange ? Math.Clamp(player.Volume + value, 0, 100) : value;
        }
        else if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        context.Output.WriteLine($"Volume: {player.Volume}");
        return ExitCode.Success;
    }
}
