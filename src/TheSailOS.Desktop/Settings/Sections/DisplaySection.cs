using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class DisplaySection : SettingsSection
{
    public DisplaySection(SettingsViewModel owner)
        : base(owner)
    {
        AddScale();
        if (Context.Host.ScreenSizes is not { Count: > 0 } sizes)
        {
            // The boot loader has chosen, and only it can choose something else.
            Add(new InfoRow(static texts => texts.Settings.Screen, () => Format(Context.Host.ScreenSize)));
            return;
        }

        Add(new ChoiceRow(
            static texts => texts.Settings.ScreenSize,
            [.. sizes.Select(size => new OptionViewModel(
                $"screen-{size.Width}x{size.Height}", () => Format(size), () => Context.Host.ScreenSize == size, () => SwitchAsync(size.Width, size.Height)))])
        {
            IsSystem = true,
        });
    }

    private static string Format((int Width, int Height) size) => $"{size.Width} × {size.Height}";

    private async Task SwitchAsync(int width, int height)
    {
        string notEnoughMemory = Context.Texts.Apps.NotEnoughMemory;
        bool isDone = await Owner.RunSystemAsync(administrator =>
        {
            if (!ScreenSizing.Fits(width, height, Runtime.Probe.FreeMemory))
            {
                throw new InvalidOperationException(notEnoughMemory);
            }

            Runtime.System.Settings.Set("screen.width", width, administrator);
            Runtime.System.Settings.Set("screen.height", height, administrator);
            Runtime.System.Log.Write(EventLevel.Info, administrator, $"Screen {width}x{height}");
        });
        if (isDone)
        {
            Context.Host.SetScreenSize(width, height);
            Refresh();
        }
    }
}
