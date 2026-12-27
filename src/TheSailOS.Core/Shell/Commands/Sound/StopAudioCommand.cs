using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Shell.Commands.Sound;

public sealed class StopAudioCommand(SoundPlayer player) : IShellCommand
{
    public string Name => "stopaudio";

    public string Summary => "Stops the sound that is playing";

    public string Usage => "stopaudio";

    public int Execute(CommandContext context)
    {
        player.Stop();
        return ExitCode.Success;
    }
}
