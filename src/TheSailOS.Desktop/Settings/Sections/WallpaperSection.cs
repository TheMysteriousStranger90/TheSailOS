using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

public sealed class WallpaperSection : SettingsSection
{
    public WallpaperSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new ChoiceRow(
            static texts => texts.Settings.Scene,
            [
                .. Enum.GetValues<WallpaperScene>().Where(scene => scene != WallpaperScene.Picture).Select(scene => new OptionViewModel(
                    $"scene-{scene}",
                    () => Texts.SceneNames[(int)scene],
                    () => Preferences.Wallpaper == scene,
                    () => Change(Preferences with { Wallpaper = scene }))
                {
                    GetPreview = () => new Backdrop(scene, Preferences.Theme, Preferences.Accent),
                }),
            ]));

        var file = new FieldViewModel("picture", () => Texts.File) { Text = Preferences.WallpaperFile, Width = 360, IsKept = true };
        Add(new FormRow(static texts => texts.Settings.Picture, () => Texts.Use, UsePictureAsync, file));
    }

    private async Task<string?> UsePictureAsync(IReadOnlyList<string> fields)
    {
        string path = fields[0];

        // The desktop reads the picture; here it is only about a wrong path.
        if (!await Owner.RunAsync(() => Runtime.System.Files.GetEntry(Desktop.Session.Identity, Desktop.Session.Resolve(path))))
        {
            return Owner.TakeMessage();
        }

        // The same name may stand for another picture now.
        Desktop.Change(Preferences with { Wallpaper = WallpaperScene.Plain });
        await Change(Preferences with { Wallpaper = WallpaperScene.Picture, WallpaperFile = path });
        return null;
    }
}
