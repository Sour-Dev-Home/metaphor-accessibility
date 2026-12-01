using System.Collections.Frozen;
using System.Globalization;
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

    // The controller binding's bits pinned by ear on 2026-11-30 against the default bindings (A 0x4000,
    // X 0x8000, Y 0x1000, LT 0x0100, Menu 0x0008, R3 0x0004; docs/findings/key-config-bindings-and-capture-static.md).
    // They agree with the pad read's mask, so BindingNames says them. Any other bit is said by its value until a by-ear
    // check pins it [NEEDS VERIFICATION].
    private const int PinnedButtons = 0x4000 | 0x8000 | 0x1000 | 0x0100 | 0x0008 | 0x0004;

    // A key whose layout name is a bare mark, which a screen reader may skip, said as its word.
    private static readonly FrozenDictionary<string, string> Marks = new (string Mark, string Word)[]
    {
        (".", "Period"), (",", "Comma"), ("/", "Slash"), ("\\", "Backslash"), (";", "Semicolon"), (":", "Colon"),
        ("'", "Apostrophe"), ("\"", "Quote"), ("`", "Grave accent"), ("´", "Acute accent"), ("^", "Caret"),
        ("~", "Tilde"), ("[", "Left bracket"), ("]", "Right bracket"), ("-", "Minus"), ("=", "Equals"), ("+", "Plus"),
        ("#", "Hash"), ("<", "Less than"), (">", "Greater than"), ("*", "Asterisk"), ("!", "Exclamation mark"),
        ("§", "Section"), ("°", "Degree"), ("¨", "Diaeresis"),
    }.ToFrozenDictionary(pair => pair.Mark, pair => pair.Word, StringComparer.Ordinal);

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

    private static string? Key(int code, Func<int, string?> keyName) =>
        code is > 0 and <= MostKeyCode && keyName(code) is { Length: > 0 } name
            ? Marks.GetValueOrDefault(name, name)
            : null;

    private static string? MouseButton(int code) => code switch
    {
        LeftButton => "left mouse button",
        RightButton => "right mouse button",
        MiddleButton => "middle mouse button",
        BackButton => "mouse button 4",
        ForwardButton => "mouse button 5",
        _ => null,
    };

    // The pinned buttons by name, then each other bit, highest first, as "button 0x2000".
    private static string Buttons(int mask)
    {
        var other = (uint)(mask & ~PinnedButtons);
        var unpinned = Enumerable.Range(0, 32).Reverse().Select(bit => 1u << bit).Where(bit => (other & bit) != 0)
            .Select(bit => string.Create(CultureInfo.InvariantCulture, $"button 0x{bit:X4}"));
        var pinned = BindingNames.SpokenButtons(mask & PinnedButtons);
        return string.Join(" and ", pinned is null ? unpinned : unpinned.Prepend(pinned));
    }
}
