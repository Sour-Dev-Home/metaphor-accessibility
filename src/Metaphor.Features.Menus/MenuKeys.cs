using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's and the help key's bindings (#754, #868), each 0 when unbound, under
/// <c>keys.menus</c>: F2 opens the menu and F1 says the help; on the pad <see cref="ChordButtons"/> held, then
/// <see cref="SettingsButton"/> or <see cref="HelpButton"/>.</summary>
public sealed record SettingsMenuBindings(int SettingsKey, int ChordButtons, int SettingsButton, int HelpKey, int HelpButton)
{
    /// <summary>F2 and F1, and LT and RT held then View or Y: the maintainer's decisions of 2026-11-23 on #754 (F2,
    /// LT+RT then View) and #868 (F1, the same chord with a face button). The idea of an F1 help key, an F2 settings
    /// menu and a trigger chord comes from Arcana (https://github.com/ChipsAhoiMcCoy/arcana, ChipsAhoiMcCoy, Zlib,
    /// v0.6.0 release notes, tag commit 73db802); the idea only, no code (CREDITS.md). Codes: F1 <c>0x70</c> and F2
    /// <c>0x71</c> (VK_F1, VK_F2 in WinUser.h, Windows SDK 10.0.26100.0), which the game's keyboard read lists when held;
    /// LT <c>0x0100</c>, RT <c>0x0200</c>, View (XInput's Back) <c>0x0001</c> and Y <c>0x1000</c> in the game's pad
    /// mask on game build 548ddc95… (both: docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). Y with the chord
    /// never reaches the game: the shoulder taps keep a chord's other button from it (#811). Whether the game binds
    /// F1 or F2 is <c>[NEEDS VERIFICATION]</c>; while the features are on, the mod keeps them.</summary>
    public static SettingsMenuBindings Default { get; } = From(ModSettings.Defaults);

    /// <summary>The bindings the settings file's <c>keys.menus</c> object names, each missing or unusable one the
    /// default.</summary>
    public static SettingsMenuBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            MenuKeys.SettingsKey.From(settings), MenuKeys.ChordButtons.From(settings),
            MenuKeys.SettingsButton.From(settings), MenuKeys.HelpKey.From(settings), MenuKeys.HelpButton.From(settings))
        {
            SettingsSecondKey = MenuKeys.SettingsSecondKey.From(settings),
            HelpSecondKey = MenuKeys.HelpSecondKey.From(settings),
        };
    }

    /// <summary>The settings menu's second key (#2407): backtick.</summary>
    public int SettingsSecondKey { get; init; }

    /// <summary>The help's second key (#2407): slash.</summary>
    public int HelpSecondKey { get; init; }
}

/// <summary>The menus project's keys, for the help key and the settings menu's key list (#868, #754). Every binding
/// the project's controls read is here; a test fails when one isn't.</summary>
public static class MenuKeys
{
    /// <summary><c>keys.menus.settingsMenuKey</c>.</summary>
    public static BoundKey SettingsKey { get; } = new("menus", "settingsMenuKey", 0x71);

    /// <summary><c>keys.menus.chordButtons</c>, held for the settings menu and the help on the pad.</summary>
    public static BoundKey ChordButtons { get; } = new("menus", "chordButtons", 0x0100 | 0x0200);

    /// <summary><c>keys.menus.settingsMenuButton</c>.</summary>
    public static BoundKey SettingsButton { get; } = new("menus", "settingsMenuButton", 0x0001);

    /// <summary><c>keys.menus.helpKey</c>.</summary>
    public static BoundKey HelpKey { get; } = new("menus", "helpKey", 0x70);

    /// <summary><c>keys.menus.settingsMenuSecondKey</c> (#2407, <see cref="SecondKey"/>).</summary>
    public static BoundKey SettingsSecondKey { get; } = new("menus", "settingsMenuSecondKey", SecondKey.Backtick);

    /// <summary><c>keys.menus.helpSecondKey</c> (#2407).</summary>
    public static BoundKey HelpSecondKey { get; } = new("menus", "helpSecondKey", SecondKey.Slash);

    /// <summary><c>keys.menus.detailsSecondKey</c> (#2407).</summary>
    public static BoundKey DetailsSecondKey { get; } = new("menus", "detailsSecondKey", SecondKey.Period);

    /// <summary><c>keys.menus.nameReadBackSecondKey</c> (#2407): Delete, which types nothing on name entry.</summary>
    public static BoundKey NameReadBackSecondKey { get; } = new("menus", "nameReadBackSecondKey", SecondKey.Delete);

    /// <summary><c>keys.report.markSecondKey</c> (#2407).</summary>
    public static BoundKey MarkSecondKey { get; } = new("report", "markSecondKey", SecondKey.Backslash);

    /// <summary><c>keys.menus.screenKeysSecondKey</c> (#2407).</summary>
    public static BoundKey ScreenKeysSecondKey { get; } = new("menus", "screenKeysSecondKey", SecondKey.Backspace);

    /// <summary><c>keys.menus.helpButton</c>.</summary>
    public static BoundKey HelpButton { get; } = new("menus", "helpButton", 0x1000);

    /// <summary><c>keys.menus.detailsKey</c>.</summary>
    public static BoundKey DetailsKey { get; } = new("menus", "detailsKey", MenuBindings.Default.DetailsKey);

    /// <summary><c>keys.menus.detailsButtons</c>.</summary>
    public static BoundKey DetailsButtons { get; } = new("menus", "detailsButtons", MenuBindings.Default.DetailsButtons);

    /// <summary><c>keys.menus.nameReadBackKey</c>.</summary>
    public static BoundKey NameReadBackKey { get; } = new("menus", "nameReadBackKey", 0x73);

    /// <summary><c>keys.report.markKey</c>.</summary>
    public static BoundKey MarkKey { get; } = new("report", "markKey", Menus.MarkKey.DefaultKey);

    /// <summary><c>keys.report.markButtons</c> (#1167), held for a second.</summary>
    public static BoundKey MarkButtons { get; } = new("report", "markButtons", Menus.MarkKey.DefaultButtons);

    /// <summary><c>keys.dialogue.readerKey</c>, the dialogue's reader binding, which the menus toggle with too.</summary>
    public static BoundKey ReaderKey { get; } = new("dialogue", "readerKey", ReaderBinding.Default.Key);

    /// <summary><c>keys.dialogue.readerButtons</c>.</summary>
    public static BoundKey ReaderButtons { get; } = new("dialogue", "readerButtons", ReaderBinding.Default.Buttons);

    /// <summary><c>keys.menus.travelMapNextKey</c> (#1579).</summary>
    public static BoundKey TravelMapNextKey { get; } = new("menus", "travelMapNextKey", 0x55);

    /// <summary><c>keys.menus.travelMapPreviousKey</c>.</summary>
    public static BoundKey TravelMapPreviousKey { get; } = new("menus", "travelMapPreviousKey", 0x59);

    /// <summary><c>keys.menus.travelMapHoldButtons</c>, held for the list's pad buttons.</summary>
    public static BoundKey TravelMapHoldButtons { get; } = new("menus", "travelMapHoldButtons", 0x0400);

    /// <summary><c>keys.menus.travelMapNextButton</c>.</summary>
    public static BoundKey TravelMapNextButton { get; } = new("menus", "travelMapNextButton", 0x0040);

    /// <summary><c>keys.menus.travelMapPreviousButton</c>.</summary>
    public static BoundKey TravelMapPreviousButton { get; } = new("menus", "travelMapPreviousButton", 0x0010);

    /// <summary>The travel map list's next-place key (#1579), as the help and the map's first opening say it.</summary>
    public static ModKey TravelMapNext { get; } =
        new("On the travel map, jump to the next place", TravelMapNextKey, TravelMapNextButton, TravelMapHoldButtons);

    /// <summary>The travel map list's previous-place key.</summary>
    public static ModKey TravelMapPrevious { get; } = new(
        "On the travel map, jump to the place before", TravelMapPreviousKey, TravelMapPreviousButton,
        TravelMapHoldButtons);

    /// <summary><c>keys.menus.travelMapObjectiveKey</c> (#1593): O, the field's objective key.</summary>
    public static BoundKey TravelMapObjectiveKey { get; } = new("menus", "travelMapObjectiveKey", 0x4F);

    /// <summary><c>keys.menus.travelMapObjectiveButton</c> (#1787): Menu, with the list's hold buttons, as the field's
    /// objective chord (<see cref="TravelMapBindings"/>).</summary>
    public static BoundKey TravelMapObjectiveButton { get; } = new("menus", "travelMapObjectiveButton", 0x0008);

    /// <summary>The travel map's objective key (#1593) and chord (#1787).</summary>
    public static ModKey TravelMapObjective { get; } = new(
        "On the travel map, jump to the objective's place", TravelMapObjectiveKey, TravelMapObjectiveButton,
        TravelMapHoldButtons);

    /// <summary>The Archetype Tree list's next-archetype key (#1728): the travel map list's bindings, shared.</summary>
    public static ModKey ArchetypeTreeNext { get; } = new(
        "On the Archetype Tree, jump to the next archetype", TravelMapNextKey, TravelMapNextButton, TravelMapHoldButtons);

    /// <summary>The Archetype Tree list's previous-archetype key.</summary>
    public static ModKey ArchetypeTreePrevious { get; } = new(
        "On the Archetype Tree, jump to the archetype before", TravelMapPreviousKey, TravelMapPreviousButton,
        TravelMapHoldButtons);

    /// <summary>The settings menu's own keys, fixed (#754).</summary>
    public static IReadOnlyList<ModKey> SettingsMenuKeys { get; } =
    [
        new("Move") { Fixed = "Up and Down, or the D-pad", FixedKeys = "Up and Down", FixedPad = "D-pad Up and Down" },
        new("Change the setting and save it")
        {
            Fixed = "Left and Right, with Shift for 5 steps, or the D-pad",
            FixedKeys = "Left or Right, with Shift for 5 steps",
            FixedPad = "D-pad Left or Right",
        },
        new("Next or previous section")
        {
            Fixed = "Page Down and Page Up, or RB and LB",
            FixedKeys = "Shift with Page Down and Page Up",
            FixedPad = "RB and LB",
        },
        new("Say what the setting does", DetailsKey, DetailsButtons) { KeySecond = DetailsSecondKey },
        new("Close the settings menu") { Fixed = "Escape, or B on the pad", FixedKeys = "Escape", FixedPad = "B" },
    ];

    /// <summary>The help key (#868), as the help says it and as a tutorial pop-up's hint names it (#806).</summary>
    public static ModKey Help { get; } = new("Say the keys for where you are", HelpKey, HelpButton, ChordButtons) { KeySecond = HelpSecondKey };

    /// <summary><c>keys.menus.screenKeysKey</c> (#1029): F11, free among the mod's keys and in no game default
    /// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md); F10 is Windows' menu key and F12 Steam's
    /// screenshot.</summary>
    public static BoundKey ScreenKeysKey { get; } = new("menus", "screenKeysKey", 0x7A);

    /// <summary><c>keys.menus.screenKeysButton</c> (#1787): B, with <see cref="ChordButtons"/> (LT and RT) held, beside
    /// the help's Y: B is <c>0x2000</c> in the game's mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build
    /// 548ddc95), the triggers are held back from the game while the chord forms (the menus' shoulder hold), and no
    /// single-button mod binding is B, so it clashes with no mod chord anywhere; B is hidden while the chord is held.
    /// </summary>
    public static BoundKey ScreenKeysButton { get; } = new("menus", "screenKeysButton", 0x2000);

    /// <summary>The screen keys key (#1029), as the help says it.</summary>
    public static ModKey ScreenKeys { get; } = new("Say the game's keys for this screen, then the mod's", ScreenKeysKey)
    {
        KeySecond = ScreenKeysSecondKey,
    };

    /// <summary>The screen keys chord (#1787), its own entry: it works outside the mod's settings menu only, where B is
    /// the menu's own (<c>KeyRebinding.SettingsMenuButtons</c>).</summary>
    public static ModKey ScreenKeysPad { get; } = new(
        "Say the game's keys for this screen, then the mod's", Button: ScreenKeysButton, Hold: ChordButtons);

    /// <summary>The settings menu's open key (#754), as the help says it and as the first-launch setup names it (#876).
    /// </summary>
    public static ModKey Settings { get; } = new("Open the mod's settings", SettingsKey, SettingsButton, ChordButtons)
    {
        KeySecond = SettingsSecondKey,
    };

    /// <summary>The key that turns automatic speech on or off (#2077): the dialogue's reader binding, which menus take
    /// too. Its settings names stay <c>dialogue.readerKey</c> and <c>readerButtons</c> so no file breaks.</summary>
    public static ModKey Reader { get; } = new(ReaderSwitchWords.Does, ReaderKey, ReaderButtons);

    /// <summary>Every key the project lists, by where it works.</summary>
    public static IReadOnlyList<KeyEntry> All { get; } = ClosingSettingsToo(KeyEntry.WithSecondKeys(
    [
        new(KeyPlaces.Anywhere, MenusFeature.SettingsMenu, Settings),
        new(KeyPlaces.Anywhere | KeyPlaces.SettingsMenu, MenusFeature.KeyHelp, Help),
        new(KeyPlaces.Anywhere | KeyPlaces.SettingsMenu, MenusFeature.ScreenKeys, ScreenKeys),
        new(KeyPlaces.Anywhere, MenusFeature.ScreenKeys, ScreenKeysPad),
        new(KeyPlaces.Anywhere | KeyPlaces.SettingsMenu, MenusFeature.MarkKey,
            new("Write a marker to the report log (pad: hold for 1 second)", MarkKey, MarkButtons)
            {
                KeySecond = MarkSecondKey,
            }),
        // R3 alone, so F2 can change it (#1166).
        new(KeyPlaces.Menu, MenusFeature.Menus, new("Read the focused item's details", DetailsKey, DetailsButtons)
        {
            ButtonRebindable = true,
            KeySecond = DetailsSecondKey,
        }),
        new(KeyPlaces.Menu, MenusFeature.Menus, Reader),
        new(KeyPlaces.Menu, MenusFeature.NameReadBack,
            new("On the name entry screen, read back the name typed", NameReadBackKey, DetailsButtons)
            {
                KeySecond = NameReadBackSecondKey,
            }),
        new(KeyPlaces.Menu, CampMenusFeature.TravelMapList, TravelMapNext),
        new(KeyPlaces.Menu, CampMenusFeature.TravelMapList, TravelMapPrevious),
        new(KeyPlaces.Menu, CampMenusFeature.TravelMapList, TravelMapObjective),
        new(KeyPlaces.Menu, CampMenusFeature.ArchetypeTreeList, ArchetypeTreeNext),
        new(KeyPlaces.Menu, CampMenusFeature.ArchetypeTreeList, ArchetypeTreePrevious),
        .. SettingsMenuKeys.Select(key => new KeyEntry(KeyPlaces.SettingsMenu, MenusFeature.SettingsMenu, key)),
    ]));

    // In the settings menu the settings key closes it, so F2 refuses the menu's own keys for its second key (#2407).
    // Only the second key's entry takes the place: the help there names "Close the settings menu", not "Open".
    private static IReadOnlyList<KeyEntry> ClosingSettingsToo(IReadOnlyList<KeyEntry> entries) =>
    [
        .. entries.Select(entry => entry.Key.IsSecondKey && entry.Key.Key == SettingsSecondKey
            ? entry with { Places = entry.Places | KeyPlaces.SettingsMenu }
            : entry),
    ];
}
