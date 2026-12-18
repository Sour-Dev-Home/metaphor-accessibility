namespace Metaphor.Core.Input;

/// <summary>A mouse button the game window's messages say went down (#1154).</summary>
public enum MouseButton
{
    Left,
    Right,
    Middle,
}

/// <summary>Controls that hear each mouse button press the game's window gets (#1154): the PC field attack is a mouse
/// button, which the game's keyboard read never lists. They only hear it; the message reaches the game unchanged.
/// </summary>
public interface IMouseControls
{
    /// <summary>Takes one press of <paramref name="button"/>.</summary>
    void MouseDown(MouseButton button);
}

/// <summary>Which window messages are a mouse button going down.</summary>
public static class MouseButtons
{
    /// <summary>The button <paramref name="message"/> presses, or null: WM_LBUTTONDOWN, WM_RBUTTONDOWN and
    /// WM_MBUTTONDOWN, and their double-click messages, which a window whose class asks for double clicks gets for a
    /// quick second press instead (WinUser.h, Windows SDK). The side buttons (WM_XBUTTONDOWN) aren't followed: only the
    /// message's WPARAM says which one, and the frame takes the message alone.</summary>
    public static MouseButton? Down(uint message) => message switch
    {
        0x201 or 0x203 => MouseButton.Left,
        0x204 or 0x206 => MouseButton.Right,
        0x207 or 0x209 => MouseButton.Middle,
        _ => null,
    };

    /// <summary>Whether <paramref name="message"/> is any mouse button going down: <see cref="Down"/>'s, and
    /// WM_XBUTTONDOWN and WM_XBUTTONDBLCLK (0x20B, 0x20D) for the side buttons (WinUser.h, Windows SDK).</summary>
    public static bool IsPress(uint message) => Down(message) is not null || message is 0x20B or 0x20D;
}
