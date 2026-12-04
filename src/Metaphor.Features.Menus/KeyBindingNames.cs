using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>A Key Configuration binding as words (#589): a key by its Windows virtual-key code, named for the player's
/// keyboard layout by the name lookup the hook layer hands in (Windows' <c>GetKeyNameText</c>), never from the game's
/// text, with a bare punctuation mark said as its word; a mouse button by the mod's own words; a controller binding by
/// its pad buttons. The game draws a binding as an image per virtual-key code
/// (docs/findings/settings-screens-inventory-static.md); that the choice keeps that code is read from its rebind check,
/// which tests a key binding against Esc's code (docs/findings/key-config-bindings-and-capture-static.md).</summary>
public static class KeyBindingNames
{
    /// <summary>What a cell the choice has cleared is said as.</summary>
    public const string Unassigned = KeyWords.Unassigned;

    /// <summary>The key binding the choice writes when it clears one; a mouse or controller binding is cleared to 0
    /// (docs/findings/key-config-bindings-and-capture-static.md). That either means "unassigned" on screen is
    /// <c>[NEEDS VERIFICATION]</c> (by ear).</summary>
    public const int KeyCleared = ActionBindings.Unbound;

    // The mouse buttons' virtual-key codes, the codes the game's mouse images are named by.
    private const int LeftButton = 1;
    private const int RightButton = 2;
    private const int MiddleButton = 4;
    private const int BackButton = 5;
    private const int ForwardButton = 6;

    // A controller cell's value is the pad mask's bits (all 16 pinned by ear on 2026-12-01, said by BindingNames) or, for
    // the camera rotations, -3 (0xfffffffd), the right stick (docs/raw-sources/key-config-pad-mask-by-ear-2026-12-01.md),
    // or, for the Move Character rows, -2 (0xfffffffe), the left stick
    // (docs/raw-sources/key-config-left-stick-by-ear-2026-12-01.md). Any other negative value is a sentinel of unknown
    // meaning and is never decoded as bits.
    private const int RightStick = -3;
    private const int LeftStick = -2;

    /// <summary>The words for <paramref name="binding"/> on <paramref name="device"/>'s tab, or null when it has none:
    /// a key the lookup can't name, or another device.</summary>
    public static string? Of(int device, int binding, Func<int, string?> keyName)
    {
        ArgumentNullException.ThrowIfNull(keyName);
        return device switch
        {
            KeyConfigTable.Keyboard => binding == KeyCleared ? Unassigned : Key(binding, keyName),
            KeyConfigTable.Mouse => binding == 0 ? Unassigned : MouseButton(binding) ?? Key(binding, keyName),
            KeyConfigTable.Controller => binding == 0 ? Unassigned : Buttons(binding),
            _ => null,
        };
    }

    private static string? Key(int code, Func<int, string?> keyName) => KeyWords.Of(code, keyName);

    private static string? MouseButton(int code) => code switch
    {
        LeftButton => "left mouse button",
        RightButton => "right mouse button",
        MiddleButton => "middle mouse button",
        BackButton => "mouse button 4",
        ForwardButton => "mouse button 5",
        _ => null,
    };

    private static string? Buttons(int mask) =>
        mask switch
        {
            RightStick => "right stick",
            LeftStick => "left stick",
            < 0 => null,
            _ => BindingNames.SpokenButtons(mask),
        };
}
