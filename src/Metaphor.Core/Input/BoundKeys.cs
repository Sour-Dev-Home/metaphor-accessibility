using System.Collections.Frozen;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>One of the game's input actions the mod names a key for: its ID in the live binding map and its default
/// key's virtual-key code.</summary>
public sealed record GameAction(int Id, int DefaultKey);

/// <summary>The game's input actions the mod's lines name keys for (#1504, #1506), matched to Key Configuration's rows
/// by their default key and pad mask: docs/raw-sources/action-default-keys-by-log-2026-12-01c.md. Game build 548ddc95…
/// (Steam build 18330018).</summary>
public static class GameActions
{
    /// <summary>Movement's W (#1029). Actions 0 to 3 hold W, S, D and A; which way each moves is [NEEDS VERIFICATION].
    /// </summary>
    public static GameAction MoveW { get; } = new(0, 0x57);

    /// <summary>Movement's S (#1029).</summary>
    public static GameAction MoveS { get; } = new(1, 0x53);

    /// <summary>Movement's D (#1029).</summary>
    public static GameAction MoveD { get; } = new(2, 0x44);

    /// <summary>Movement's A (#1029).</summary>
    public static GameAction MoveA { get; } = new(3, 0x41);

    /// <summary>Common's Confirm: Space.</summary>
    public static GameAction Confirm { get; } = new(4, 0x20);

    /// <summary>Common's Cancel/Back: C.</summary>
    public static GameAction Cancel { get; } = new(5, 0x43);

    /// <summary>The Menu action: Tab, pad Menu. The name entry's confirm step takes it to confirm
    /// (docs/findings/name-entry-enter-is-a-window-character.md); Tab opened Settings' Restore Defaults by ear on
    /// 2026-12-04 (#1565). That the settings pages take this action rather than another Tab one is [NEEDS VERIFICATION].
    /// </summary>
    public static GameAction Menu { get; } = new(6, 0x09);

    /// <summary>Action 11, F, pad Y: the name entry's change-name, which the confirm step takes back to typing
    /// (docs/findings/name-entry-enter-is-a-window-character.md), and the Archetype Tree's Details and the details
    /// page's Archetype Explanation (docs/findings/archetype-screens-prompt-sets-static.md).</summary>
    public static GameAction Details { get; } = new(11, 0x46);

    /// <summary>The message window's Log, also the field bar's: B (docs/findings/prompt-bar-sets-from-guide-tables.md,
    /// as are the actions below up to Archetype).</summary>
    public static GameAction Log { get; } = new(18, 0x42);

    /// <summary>The message window's Auto: X.</summary>
    public static GameAction Auto { get; } = new(25, 0x58);

    /// <summary>The scene message window's Skip: F.</summary>
    public static GameAction SkipScene { get; } = new(26, 0x46);

    /// <summary>The field bar's Map: M.</summary>
    public static GameAction FieldMap { get; } = new(34, 0x4D);

    /// <summary>The field bar's Blade-riding: V.</summary>
    public static GameAction BladeRiding { get; } = new(50, 0x56);

    /// <summary>The field bar's Requests: 3.</summary>
    public static GameAction Requests { get; } = new(51, 0x33);

    /// <summary>The field bar's Royal Virtues: 9.</summary>
    public static GameAction RoyalVirtues { get; } = new(56, 0x39);

    /// <summary>The field bar's Travellers' Voices: N.</summary>
    public static GameAction TravellersVoices { get; } = new(57, 0x4E);

    /// <summary>The field bar's Follower: 1.</summary>
    public static GameAction Follower { get; } = new(58, 0x31);

    /// <summary>The field bar's Popularity Ranking: 7.</summary>
    public static GameAction PopularityRanking { get; } = new(60, 0x37);

    /// <summary>The field bar's Gallica: T.</summary>
    public static GameAction Gallica { get; } = new(61, 0x54);

    /// <summary>The field bar's Fae Sight: G.</summary>
    public static GameAction FaeSight { get; } = new(62, 0x47);

    /// <summary>The field bar's Save: 2.</summary>
    public static GameAction FieldSave { get; } = new(63, 0x32);

    /// <summary>The field bar's Memorandum: 4.</summary>
    public static GameAction FieldMemorandum { get; } = new(64, 0x34);

    /// <summary>The field bar's one action without words, E and pad A: talk or check is [NEEDS VERIFICATION].</summary>
    public static GameAction FieldAction { get; } = new(67, 0x45);

    /// <summary>The field bar's Menu: Tab, pad Menu.</summary>
    public static GameAction FieldMenu { get; } = new(68, 0x09);

    /// <summary>Battle's Skill (the wheel's Archetype): E.</summary>
    public static GameAction Archetype { get; } = new(77, 0x45);

    /// <summary>Battle's Wield Arms (Melee): F.</summary>
    public static GameAction Melee { get; } = new(78, 0x46);

    /// <summary>Battle's Use Synthesis: Q.</summary>
    public static GameAction Synthesis { get; } = new(79, 0x51);

    /// <summary>Battle's Raise Defences (Guard): H.</summary>
    public static GameAction Guard { get; } = new(80, 0x48);

    /// <summary>Battle's Yield Turn (Pass): N.</summary>
    public static GameAction Pass { get; } = new(81, 0x4E);

    /// <summary>Battle's Use Item: R.</summary>
    public static GameAction Item { get; } = new(82, 0x52);

    /// <summary>Battle's Analyse: T.</summary>
    public static GameAction Analyse { get; } = new(83, 0x54);

    /// <summary>Battle's Tactics/Escape: Tab.</summary>
    public static GameAction Tactics { get; } = new(84, 0x09);

    /// <summary>Battle's Status: 2.</summary>
    public static GameAction Status { get; } = new(85, 0x32);

    /// <summary>Battle's Auto-Battle: 3.</summary>
    public static GameAction AutoBattle { get; } = new(86, 0x33);

    /// <summary>The wheel's Target right, D-pad right: Right. The battle bar's Target slot takes 87 and 88
    /// (docs/findings/prompt-bar-sets-from-guide-tables.md).</summary>
    public static GameAction TargetRight { get; } = new(87, 0x27);

    /// <summary>The wheel's Target left, D-pad left: Left.</summary>
    public static GameAction TargetLeft { get; } = new(88, 0x25);

    /// <summary>The wheel's Formation up, D-pad up: Up. The battle bar's Formation slot takes 89 and 90 (the same
    /// finding).</summary>
    public static GameAction FormationUp { get; } = new(89, 0x26);

    /// <summary>The wheel's Formation down, D-pad down: Down.</summary>
    public static GameAction FormationDown { get; } = new(90, 0x28);

    /// <summary>Battle's Retry: 1.</summary>
    public static GameAction Retry { get; } = new(91, 0x31);

    /// <summary>Battle's Assist: 5.</summary>
    public static GameAction Assist { get; } = new(92, 0x35);

    /// <summary>The Archetype Tree's Skill Inheritance: action 16, H, pad X (the same finding).</summary>
    public static GameAction SkillInheritance { get; } = new(16, 0x48);

    /// <summary>The details page's Rotate: action 98, which no key holds by default and whose default pad value is the
    /// right stick (the same finding).</summary>
    public static GameAction Rotate { get; } = new(98, ActionBindings.Unbound);

    /// <summary>Action 9, 1, pad LB: with <see cref="ShoulderRight"/> the menus' paired "Switch" and "Formation" rows
    /// (docs/findings/camp-screens-prompt-sets-static.md). Which way each steps is [NEEDS VERIFICATION].</summary>
    public static GameAction ShoulderLeft { get; } = new(9, 0x31);

    /// <summary>Action 8, 3, pad RB: the other half of <see cref="ShoulderLeft"/>'s pair.</summary>
    public static GameAction ShoulderRight { get; } = new(8, 0x33);

    /// <summary>Action 10, F, pad Y: the main menu's Archetype Tree (the same finding).</summary>
    public static GameAction ArchetypeTree { get; } = new(10, 0x46);

    /// <summary>Action 16, H, pad X, as <see cref="SkillInheritance"/>: by the screen, Change Party, Strongest, Select,
    /// Jump to Map and the details page's Skill Description (the same finding).</summary>
    public static GameAction ScreenAction { get; } = new(16, 0x48);

    /// <summary>Action 17, H, pad X: Party's Tactics (docs/findings/guide-set-by-screen-class-static.md).</summary>
    public static GameAction PartyTactics { get; } = new(17, 0x48);

    /// <summary>Action 40, F, pad Y: the shop list's "Available Archetypes" and "Party Display" (the camp finding).
    /// </summary>
    public static GameAction ShopDisplay { get; } = new(40, 0x46);

    /// <summary>Action 65, E, pad RT: the quantity box's Max (the camp finding).</summary>
    public static GameAction Max { get; } = new(65, 0x45);

    /// <summary>Action 66, Q, pad LT: the quantity box's Min.</summary>
    public static GameAction Min { get; } = new(66, 0x51);
}

/// <summary>The key a game action is bound to now, as words (#1504, #1506): read from the game's live binding map
/// (<see cref="ActionBindings"/>, which Key Configuration's OK rewrites), named for the player's keyboard layout by the
/// hook layer's lookup, else by the mod's fixed name; while the map is unread or lacks the action, the default key's
/// fixed name, as the lines said before the map was read.</summary>
public sealed class BoundKeys
{
    // The pad values that name a stick instead of buttons.
    private const int LeftStick = -2;
    private const int RightStick = -3;

    private readonly Func<IReadOnlyDictionary<int, ActionBinding>?> bindings;
    private readonly Func<int, string?> keyName;

    /// <param name="bindings">The live map, or null when unread.</param>
    /// <param name="keyName">A key's layout name by its virtual-key code, or null when it has none.</param>
    public BoundKeys(Func<IReadOnlyDictionary<int, ActionBinding>?> bindings, Func<int, string?> keyName)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(keyName);
        this.bindings = bindings;
        this.keyName = keyName;
    }

    /// <summary>Keys that always say their defaults' fixed names: no map, no layout names.</summary>
    public static BoundKeys Defaults { get; } = new(() => null, _ => null);

    /// <summary>Whether the live map has been read; until then every key is a default.</summary>
    public bool IsLive => bindings() is not null;

    /// <summary>The virtual-key code <paramref name="action"/> is bound to now: the live map's, else the default key;
    /// <see cref="ActionBindings.Unbound"/> when cleared.</summary>
    public int Key(GameAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return bindings() is { } live && live.TryGetValue(action.Id, out var binding) ? binding.Key : action.DefaultKey;
    }

    /// <summary>The pad mask <paramref name="action"/> is bound to now (#1188): the live map's, else its default single
    /// button (<see cref="PadIconButtons.DefaultMask"/>); 0 when it has none, a stick or is cleared.</summary>
    public int Pad(GameAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var mask = bindings() is { } live && live.TryGetValue(action.Id, out var binding)
            ? binding.Pad
            : PadIconButtons.DefaultMask(action.Id);
        return mask > 0 ? mask & 0xFFFF : 0;
    }

    /// <summary>The words for <paramref name="action"/>'s pad button now (#1506): the live map's pad mask, which the
    /// game's press test reads before the key (docs/findings/pad-confirm-cancel-bindings-static.md), else the default
    /// button's; <see cref="KeyWords.Unassigned"/> when cleared or on a stick.</summary>
    public string PadName(GameAction action) =>
        BindingNames.SpokenButtons(Pad(action)) ?? KeyWords.Unassigned;

    /// <summary>The words for the pad button the game now draws for a button whose default is
    /// <paramref name="defaultMask"/> (<see cref="PadIconButtons.Current"/>, #1229): the one rebound button of the
    /// actions defaulting to it, else the default itself; null while the map is unread, as a default could be wrong for a
    /// player who swapped buttons, or when the result isn't a single sayable button (#2012).
    /// </summary>
    public string? PadButtonDefaultingTo(int defaultMask) =>
        bindings() is { } live ? BindingNames.SpokenButtons(PadIconButtons.Current(defaultMask, live)) : null;

    /// <summary>The words for <paramref name="action"/>'s key or pad button on <paramref name="device"/> as the live map
    /// holds it, never a default (#2025); null while the map or the action is unread, when it is cleared, or when the
    /// device isn't known.</summary>
    public string? LiveName(GameAction action, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (bindings() is not { } live || !live.ContainsKey(action.Id))
        {
            return null;
        }
        var name = device switch
        {
            InputDevice.Keyboard => Name(action),
            InputDevice.Controller => PadName(action),
            _ => null,
        };
        return name is { Length: > 0 } and not KeyWords.Unassigned ? name : null;
    }

    /// <summary>The stick <paramref name="action"/> is bound to on the pad now ("the right stick"), as the live map holds
    /// it (#1029); null while the map or the action is unread, or when it holds buttons or nothing.</summary>
    public string? LiveStick(GameAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return bindings() is { } live && live.TryGetValue(action.Id, out var binding)
            ? binding.Pad switch { LeftStick => "the left stick", RightStick => "the right stick", _ => null }
            : null;
    }

    /// <summary>The words for what moves the player left and right on <paramref name="device"/> as the live map holds
    /// it (#2042): "the left stick", or the two keys, "A and D"; null when the map or either way is unread, cleared or
    /// on anything else, or the device isn't known. On the pad both ways hold a stick's sentinel
    /// (docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md), and which stick each names is
    /// docs/raw-sources/key-config-left-stick-by-ear-2026-12-01.md. Which of D and A is which way doesn't matter here.
    /// Game build 548ddc95… (Steam build 18330018).</summary>
    public string? LiveSideways(InputDevice? device)
    {
        if (device is InputDevice.Controller)
        {
            return bindings() is { } live && live.TryGetValue(GameActions.MoveA.Id, out var left) &&
                live.TryGetValue(GameActions.MoveD.Id, out var right) && left.Pad == right.Pad
                ? left.Pad switch { LeftStick => "the left stick", RightStick => "the right stick", _ => null }
                : null;
        }
        return LiveName(GameActions.MoveA, device) is { } a && LiveName(GameActions.MoveD, device) is { } d
            ? $"{a} and {d}"
            : null;
    }

    /// <summary>The words for <paramref name="action"/>'s key now.</summary>
    public string Name(GameAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (bindings() is not { } live || !live.TryGetValue(action.Id, out var binding))
        {
            return BindingNames.SpokenKey(action.DefaultKey) ?? "";
        }
        return binding.Key == ActionBindings.Unbound
            ? KeyWords.Unassigned
            : KeyWords.Of(binding.Key, keyName) ?? BindingNames.SpokenKey(binding.Key) ?? KeyWords.Unassigned;
    }
}

/// <summary>A key's layout name as said (#589): the lookup's name for a virtual-key code, a bare mark, which a
/// screen reader may skip, said as its word.</summary>
public static class KeyWords
{
    /// <summary>What a cleared binding is said as.</summary>
    public const string Unassigned = "unassigned";

    private const int MostKeyCode = 0xFE;

    private static readonly FrozenDictionary<string, string> Marks = new (string Mark, string Word)[]
    {
        (".", "Period"), (",", "Comma"), ("/", "Slash"), ("\\", "Backslash"), (";", "Semicolon"), (":", "Colon"),
        ("'", "Apostrophe"), ("\"", "Quote"), ("`", "Grave accent"), ("´", "Acute accent"), ("^", "Caret"),
        ("~", "Tilde"), ("[", "Left bracket"), ("]", "Right bracket"), ("-", "Minus"), ("=", "Equals"), ("+", "Plus"),
        ("#", "Hash"), ("<", "Less than"), (">", "Greater than"), ("*", "Asterisk"), ("!", "Exclamation mark"),
        ("§", "Section"), ("°", "Degree"), ("¨", "Diaeresis"),
    }.ToFrozenDictionary(pair => pair.Mark, pair => pair.Word, StringComparer.Ordinal);

    /// <summary>The key's name from <paramref name="keyName"/>, its mark as a word; null when the code is no key or
    /// the lookup has no name for it.</summary>
    public static string? Of(int code, Func<int, string?> keyName)
    {
        ArgumentNullException.ThrowIfNull(keyName);
        return code is > 0 and <= MostKeyCode && keyName(code) is { Length: > 0 } name
            ? Marks.GetValueOrDefault(name, name)
            : null;
    }
}
