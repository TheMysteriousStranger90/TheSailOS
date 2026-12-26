using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class SoundSection : SettingsSection
{
    public SoundSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new StepperRow(
            static texts => texts.Settings.Volume,
            [.. Enumerable.Range(0, 11).Select(step => 10 * step)],
            () => Runtime.Sound.Volume,
            volume => Owner.RunAsync(() => Runtime.Sound.Volume = volume),
            static volume => $"{volume} %"));
        Add(new ButtonRow(
            texts => new SettingText(texts.Settings.TestSound.Title, Runtime.Sound.IsAvailable ? "" : texts.NoSoundCard),
            new RowButton("test-sound", () => Context.Texts.TestTone, () => Owner.RunAsync(() => Runtime.Sound.Beep(660, 400)))));
        AddNotificationSound();
    }
}
