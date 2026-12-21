using System.Collections.Frozen;
using System.Globalization;

namespace Metaphor.Core.Settings;

/// <summary>The names a player writes for keys and pad buttons in the settings file's <c>keys</c> object (#661), and
/// the codes the controls compare with the game's reads. <c>none</c> leaves an action unbound.</summary>
public static class BindingNames
{
    /// <summary>What a player writes to leave an action unbound.</summary>
    public const string None = "none";

    // Windows virtual-key codes (VK_* in WinUser.h, Windows SDK 10.0.26100.0): letters are their capital's ASCII code,
    // digits their ASCII code, F1 to F24 0x70 to 0x87, [ VK_OEM_4 0xDB and ] VK_OEM_6 0xDD (US layout), and the named
    // keys below by their VK_* names. The game's keyboard read lists codes 8 to 0xEF:
    // docs/raw-sources/pad-and-keyboard-state-2026-11-16.md. A code with no name here is written as its hex, "0xBA"
    // (#1166), since F2 binds any key that read lists.
    private static readonly (string Name, int Code)[] NamedKeys = [.. Enumerable.Range('A', 26)
        .Select(code => (Name: ((char)code).ToString(), Code: code))
        .Concat(Enumerable.Range('0', 10).Select(code => (Name: ((char)code).ToString(), Code: code)))
        .Concat(Enumerable.Range(1, 24).Select(n => (Name: string.Create(CultureInfo.InvariantCulture, $"F{n}"), Code: 0x6F + n)))
        .Concat(Enumerable.Range(0, 10).Select(n => (Name: string.Create(CultureInfo.InvariantCulture, $"Numpad{n}"), Code: 0x60 + n)))
        .Concat([
            (Name: "[", Code: 0xDB), (Name: "]", Code: 0xDD), (Name: "Backspace", Code: 0x08), (Name: "Tab", Code: 0x09),
            (Name: "Enter", Code: 0x0D), (Name: "Pause", Code: 0x13), (Name: "CapsLock", Code: 0x14),
            (Name: "Space", Code: 0x20), (Name: "PageUp", Code: 0x21), (Name: "PageDown", Code: 0x22),
            (Name: "End", Code: 0x23), (Name: "Home", Code: 0x24), (Name: "Left", Code: 0x25), (Name: "Up", Code: 0x26),
            (Name: "Right", Code: 0x27), (Name: "Down", Code: 0x28), (Name: "PrintScreen", Code: 0x2C),
            (Name: "Insert", Code: 0x2D), (Name: "Delete", Code: 0x2E), (Name: "NumpadMultiply", Code: 0x6A),
            (Name: "NumpadAdd", Code: 0x6B), (Name: "NumpadSubtract", Code: 0x6D), (Name: "NumpadDecimal", Code: 0x6E),
            (Name: "NumpadDivide", Code: 0x6F), (Name: "NumLock", Code: 0x90), (Name: "ScrollLock", Code: 0x91),
        ])];

    private static readonly FrozenDictionary<string, int> KeyCodes =
        NamedKeys.ToFrozenDictionary(key => key.Name, key => key.Code, StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<int, string> KeyNames = NamedKeys.ToFrozenDictionary(key => key.Code, key => key.Name);

    // The codes the game's keyboard read lists (the raw source above): 8 to 0xEF, less those in its two skip tables,
    // 0xF7E71000 for codes below 32 and 0x1FFFFFE003FFFF from 0xA6. A hex name for any other code is no key.
    private const int FirstListedKey = 0x08;
    private const int LastListedKey = 0xEF;
    private const uint SkippedBelow32 = 0xF7E71000;
    private const ulong SkippedFromA6 = 0x1FFFFFE003FFFF;

    /// <summary>Whether the game's keyboard read lists <paramref name="code"/> when it is held.</summary>
    public static bool Listed(int code) =>
        code is >= FirstListedKey and <= LastListedKey &&
        (code >= 32 || (SkippedBelow32 & (1u << code)) == 0) &&
        (code < 0xA6 || code - 0xA6 >= 64 || (SkippedFromA6 & (1ul << (code - 0xA6))) == 0);

    // Bits of the game's 16-bit pad mask by XInput button, on game build 548ddc95 (Steam build 18330018):
    // docs/raw-sources/pad-and-keyboard-state-2026-11-16.md. The triggers count as held past 30.
    private static readonly FrozenDictionary<string, int> ButtonBits = new Dictionary<string, int>
    {
        ["A"] = 0x4000,
        ["B"] = 0x2000,
        ["X"] = 0x8000,
        ["Y"] = 0x1000,
        ["LB"] = 0x0400,
        ["RB"] = 0x0800,
        ["LT"] = 0x0100,
        ["RT"] = 0x0200,
        ["Start"] = 0x0008,
        ["Back"] = 0x0001,
        ["LS"] = 0x0002,
        ["RS"] = 0x0004,
        ["DpadUp"] = 0x0010,
        ["DpadDown"] = 0x0040,
        ["DpadLeft"] = 0x0080,
        ["DpadRight"] = 0x0020,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    // How the help key and the settings menu say each button (#868): the controller's own names where the file's
    // differ (Back is View, Start is Menu, the stick presses L3 and R3), in the file's order.
    private static readonly (string Name, string Said)[] SaidButtons =
    [
        ("LB", "LB"), ("RB", "RB"), ("LT", "LT"), ("RT", "RT"), ("A", "A"), ("B", "B"), ("X", "X"), ("Y", "Y"),
        ("Start", "Menu"), ("Back", "View"), ("LS", "L3"), ("RS", "R3"), ("DpadUp", "D-pad up"),
        ("DpadDown", "D-pad down"), ("DpadLeft", "D-pad left"), ("DpadRight", "D-pad right"),
    ];

    /// <summary>A key's code as said: its name in the file ("R", "F8"), the brackets as words; null for none.
    /// </summary>
    public static string? SpokenKey(int code)
    {
        if (code == 0)
        {
            return null;
        }
        if (code == 0xDB)
        {
            return "left bracket";
        }
        if (code == 0xDD)
        {
            return "right bracket";
        }
        // VK_OEM_MINUS, VK_OEM_PLUS, VK_OEM_1 and VK_OEM_7 (US layout), the battle's party keys (#1719): written by
        // their hex, said by name.
        switch (code)
        {
            case 0xBD:
                return "minus";
            case 0xBB:
                return "equals";
            case 0xBA:
                return "semicolon";
            case 0xDE:
                return "apostrophe";
            case 0xBC:
                return "comma";
            case 0xBE:
                return "period";
            case 0xBF:
                return "slash";
            case 0xC0:
                return "backtick";
            case 0xDC:
                return "backslash";
        }
        return KeyNames.GetValueOrDefault(code) ?? string.Create(CultureInfo.InvariantCulture, $"key {code}");
    }

    /// <summary>The name the settings file stores a key's code by (#1166): its name, "K", "F5", "Space", or its hex,
    /// "0xBA", when it has none; <see cref="None"/> for 0.</summary>
    public static string KeyName(int code) =>
        code == 0
            ? None
            : KeyNames.GetValueOrDefault(code) ?? string.Create(CultureInfo.InvariantCulture, $"0x{code:X2}");

    /// <summary>The name the settings file stores a pad mask by, its buttons joined by <c>+</c> in the file's order,
    /// "LT+RT"; <see cref="None"/> for 0.</summary>
    public static string ButtonsName(int mask)
    {
        var names = ButtonBits.Where(pair => (pair.Value & mask) != 0).OrderBy(pair => Array.FindIndex(
            SaidButtons, button => string.Equals(button.Name, pair.Key, StringComparison.OrdinalIgnoreCase)))
            .Select(pair => pair.Key).ToList();
        return names.Count == 0 ? None : string.Join('+', names);
    }

    /// <summary>A pad mask as said, its buttons joined by "and": "LT and RT"; null for none.</summary>
    public static string? SpokenButtons(int mask)
    {
        var said = SaidButtons.Where(button => (ButtonBits[button.Name] & mask) != 0).Select(button => button.Said)
            .ToList();
        return said.Count == 0 ? null : string.Join(" and ", said);
    }

    /// <summary>A pad chord as said, "LT and RT with Y": <paramref name="hold"/> held, then <paramref name="button"/>;
    /// the button alone when nothing is held; null when there is no button.</summary>
    public static string? SpokenChord(int hold, int button)
    {
        var last = SpokenButtons(button);
        return last is null ? null : SpokenButtons(hold) is { } held ? $"{held} with {last}" : last;
    }

    /// <summary>Whether a binding named <paramref name="name"/> in the file holds pad buttons rather than a key: its
    /// name ends in <c>Button</c> or <c>Buttons</c>.</summary>
    public static bool IsButtons(string name) =>
        name.EndsWith("Button", StringComparison.Ordinal) || name.EndsWith("Buttons", StringComparison.Ordinal);

    /// <summary>Whether a binding named <paramref name="name"/> holds a key: its name ends in <c>Key</c>.</summary>
    public static bool IsKey(string name) => name.EndsWith("Key", StringComparison.Ordinal);

    /// <summary>The virtual-key code of a key's name in any case, 0 for <see cref="None"/>, null for anything else.
    /// </summary>
    public static int? Key(string? text)
    {
        var name = text?.Trim();
        if (string.Equals(name, None, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        if (name is null)
        {
            return null;
        }
        if (KeyCodes.TryGetValue(name, out var code))
        {
            return code;
        }
        return name.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(name.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex) &&
            Listed(hex)
                ? hex
                : null;
    }

    /// <summary>The pad mask of button names joined by <c>+</c>, held together, in any case; 0 for
    /// <see cref="None"/>, null when any name is unknown.</summary>
    public static int? Buttons(string? text)
    {
        if (string.Equals(text?.Trim(), None, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var mask = 0;
        foreach (var part in text.Split('+'))
        {
            if (!ButtonBits.TryGetValue(part.Trim(), out var bit))
            {
                return null;
            }
            mask |= bit;
        }
        return mask;
    }
}
