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
        Add(new StepperRow(
            static texts => texts.Settings.EffectsVolume,
            [.. Enumerable.Range(0, 11).Select(step => 10 * step)],
            () => Runtime.Sound.EffectsVolume,
            volume => Owner.RunAsync(() => Runtime.Sound.EffectsVolume = volume),
            static volume => $"{volume} %"));
        if (Runtime.Sound.Cards.Count > 1)
        {
            Add(new ChoiceRow(
                static texts => texts.Settings.SoundCardChoice,
                [.. Runtime.Sound.Cards.Select((path, number) => new OptionViewModel(
                    $"sound-card-{number + 1}",
                    () => $"{number + 1}: {FindMaker(path)}",
                    () => Runtime.Sound.Card == number,
                    () => Owner.RunAsync(() => Runtime.System.Settings.Set("sound.card", number, Desktop.Session.UserName))))]));
        }

        Add(new ButtonRow(
            texts => new SettingText(texts.Settings.TestSound.Title, Runtime.Sound.IsAvailable ? "" : texts.NoSoundCard),
            new RowButton("test-sound", () => Context.Texts.TestTone, () => Owner.RunAsync(() => Runtime.Sound.Beep(660, 400)))));
        AddNotificationSound();
    }

    private string FindMaker(string path) => Runtime.Probe.GetDevices().FirstOrDefault(device => device.Path == path) is { } device ? device.Maker ?? device.Id ?? path : path;
}
