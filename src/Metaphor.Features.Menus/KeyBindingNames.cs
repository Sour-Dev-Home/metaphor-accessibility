using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>A Key Configuration binding as words (#589): a key by its Windows virtual-key code, named for the player's
/// keyboard layout by the name lookup the hook layer hands in (Windows' <c>GetKeyNameText</c>), never from the game's
/// text; a mouse button by the mod's own words. The game draws a binding as an image per virtual-key code
/// (docs/findings/settings-screens-inventory-static.md); that the choice keeps that code is read from its rebind check,
/// which tests a key binding against Esc's code (docs/findings/key-config-bindings-and-capture-static.md). A controller
/// binding's numbering is <c>[NEEDS VERIFICATION]</c>, so it has no words yet.</summary>
public static class KeyBindingNames
{
    /// <summary>What a cell the choice has cleared is said as.</summary>
    public const string Unassigned = "unassigned";

    /// <summary>The key binding the choice writes when it clears one; a mouse or controller binding is cleared to 0
    /// (docs/findings/key-config-bindings-and-capture-static.md). That either means "unassigned" on screen is
    /// <c>[NEEDS VERIFICATION]</c> (by ear).</summary>
    public const int KeyCleared = 10000;

    // The mouse buttons' virtual-key codes, the codes the game's mouse images are named by.
    private const int LeftButton = 1;
    private const int RightButton = 2;
    private const int MiddleButton = 4;
    private const int BackButton = 5;
    private const int ForwardButton = 6;
    private const int MostKeyCode = 0xFE;

    /// <summary>The words for <paramref name="binding"/> on <paramref name="device"/>'s tab, or null when it has none:
    /// a controller binding, or a key the lookup can't name.</summary>
    public static string? Of(int device, int binding, Func<int, string?> keyName)
    {
        ArgumentNullException.ThrowIfNull(keyName);
        return device switch
        {
            KeyConfigTable.Keyboard => binding == KeyCleared ? Unassigned : Key(binding, keyName),
            KeyConfigTable.Mouse => binding == 0 ? Unassigned : MouseButton(binding) ?? Key(binding, keyName),
            _ => null,
        };
    }

    private static string? Key(int code, Func<int, string?> keyName) =>
        code is > 0 and <= MostKeyCode && keyName(code) is { Length: > 0 } name ? name : null;

    private static string? MouseButton(int code) => code switch
    {
        LeftButton => "left mouse button",
        RightButton => "right mouse button",
        MiddleButton => "middle mouse button",
        BackButton => "mouse button 4",
        ForwardButton => "mouse button 5",
        _ => null,
    };
}
