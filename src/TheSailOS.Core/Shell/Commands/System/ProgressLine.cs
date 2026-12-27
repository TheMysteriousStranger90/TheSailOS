namespace TheSailOS.Core.Shell.Commands.System;

/// <summary>Tells every now and then how far something is that takes a while.</summary>
internal static class ProgressLine
{
    private const int Step = 20;

    /// <param name="output">Gets the lines.</param>
    /// <returns>What to call with the percent that are done.</returns>
    public static Action<int> Create(TextWriter output)
    {
        int next = Step;
        return percent =>
        {
            if (percent >= next)
            {
                next = (percent / Step * Step) + Step;
                output.WriteLine($"{percent} %");
            }
        };
    }
}
