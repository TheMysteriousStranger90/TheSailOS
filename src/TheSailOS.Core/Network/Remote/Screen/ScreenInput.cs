namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>What somebody has done in the browser.</summary>
/// <param name="Kind">Which of the others counts.</param>
/// <param name="X">The column of the mouse.</param>
/// <param name="Y">The row of the mouse.</param>
/// <param name="Buttons">The buttons that are down: 1 left, 2 right, 4 middle, as browsers count them.</param>
/// <param name="Modifiers">The keys held down: 1 Shift, 2 Ctrl, 4 Alt.</param>
/// <param name="Lines">How far the wheel was turned. Positive is up.</param>
/// <param name="Code">The place of the key as browsers call it, such as KeyA.</param>
/// <param name="Text">What the key types, or the text for the clipboard.</param>
public readonly record struct ScreenInput(
    ScreenInputKind Kind, int X = 0, int Y = 0, int Buttons = 0, int Modifiers = 0, int Lines = 0, string Code = "", string Text = "");
