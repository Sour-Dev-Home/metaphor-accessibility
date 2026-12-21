namespace Metaphor.Core.Input;

/// <summary>The laptop-friendly second keys of the F-key actions (#2407): many laptops need Fn for the F-keys. Each is
/// one unmodified key on the main keyboard (no numpad, no Alt with a letter, no Fn, no screen reader key) that no game
/// action holds where the mod's action works, and the same second key means the same action everywhere. The advice
/// comes from aradix85's game-accessibility-mod-primer (https://github.com/aradix85/game-accessibility-mod-primer,
/// CC BY 4.0, commit 8a0ff8ece9b5b3eec0672e490fcd9cb6af24825d, README.md section 4; CREDITS.md): the idea only, no
/// text copied.
/// <para>Free by the game's default keys (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build
/// 548ddc95…, Steam build 18330018): no action holds Backspace, Delete, comma, period, slash, backtick or backslash (the table has no row for action 94,
/// and lists actions only, not a key a game menu reads by itself: [NEEDS VERIFICATION] by ear). 5
/// is only Assist, in a battle, so it is free in the field; 9 is only Royal Virtues, in the field, so it is free in a
/// battle. The codes are VK_* in WinUser.h (Windows SDK 10.0.26100.0), the punctuation by the US layout, all listed by
/// the game's keyboard read (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).</para></summary>
public static class SecondKey
{
    public const int Backspace = 0x08;
    public const int Delete = 0x2E;
    public const int Five = 0x35;
    public const int Nine = 0x39;
    public const int Comma = 0xBC;
    public const int Period = 0xBE;
    public const int Slash = 0xBF;
    public const int Backtick = 0xC0;
    public const int Backslash = 0xDC;

    /// <summary>The code this read's <paramref name="keys"/> are compared with for an action bound to
    /// <paramref name="key"/> and <paramref name="second"/> (0 for none): the second while it is held and the first
    /// isn't, else the first, so the action reads one code and a press of either does it.</summary>
    public static int Of(IReadOnlyList<int> keys, int key, int second)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return second != 0 && keys.Contains(second) && (key == 0 || !keys.Contains(key)) ? second : key;
    }
}
