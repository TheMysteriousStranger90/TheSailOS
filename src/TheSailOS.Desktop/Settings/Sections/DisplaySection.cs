using TheSailOS.Core.Logging;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage.Boot;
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
            if (Runtime.Disks.HasBootMenu)
            {
                Add(new ChoiceRow(
                    static texts => texts.Settings.ScreenAtStart,
                    [
                        CreateOption((0, 0), () => Texts.ScreenAutomatic),
                        .. BootMenu.Sizes.OrderBy(static size => size.Width).Select(size => CreateOption(size, () => Format(size))),
                    ])
                {
                    IsSystem = true,
                });
                return;
            }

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

    /// <summary>The boot loader sets the size at the next start.</summary>
    private OptionViewModel CreateOption((int Width, int Height) size, Func<string> text) => new(
        $"start-{size.Width}x{size.Height}",
        text,
        () => (Runtime.System.Settings["screen.width"], Runtime.System.Settings["screen.height"]) == size,
        () => Owner.RunSystemAsync(administrator => Save(size.Width, size.Height, administrator)));

    private void Save(int width, int height, string administrator)
    {
        Runtime.System.Settings.Set("screen.width", width, administrator);
        Runtime.System.Settings.Set("screen.height", height, administrator);
        Runtime.System.Log.Write(EventLevel.Info, administrator, $"Screen {width}x{height}");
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

            Save(width, height, administrator);
        });
        if (isDone)
        {
            Context.Host.SetScreenSize(width, height);
            Refresh();
        }
    }
}
