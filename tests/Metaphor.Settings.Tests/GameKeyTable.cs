using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>One row of the game's Key Configuration, Keyboard tab: its <see cref="Tab"/>, spoken <see cref="Row"/>
/// number, <see cref="Action"/> label, default key as a virtual-key code and where it is live.</summary>
public sealed record GameKeyRow(string Tab, int Row, string Action, int Key, KeyPlaces Places);

/// <summary>The game's default keyboard bindings outside and inside battle (#1503), as read aloud in Key
/// Configuration on 2026-12-04 and saved in docs/raw-sources/default-keyboard-bindings-by-ear-2026-12-04.md (game build
/// 548ddc95, Steam build 18330018). Not every row was visited, so rows missing here are unrecorded, not unbound. Keys
/// are the virtual-key codes of docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, which is also where the
/// Common tab's cursor rows (spoken "Num 8, 2, 4, 6", #1538) get the arrow codes. Places: the Common tab is live
/// everywhere except the camera rows, which the Battle tab lacks (Field); Event is Dialogue; Field and Dungeon are
/// Field; Battle is Battle. Which places each row is live in is [NEEDS VERIFICATION] by ear.</summary>
public static class GameKeyTable
{
    private const KeyPlaces Everywhere = KeyPlaces.Anywhere | KeyPlaces.Dialogue | KeyPlaces.Menu | KeyPlaces.Field |
        KeyPlaces.Battle | KeyPlaces.SettingsMenu;

    public static IReadOnlyList<GameKeyRow> All { get; } =
    [
        new("Common", 1, "Move Character Forward", 0x57, Everywhere),
        new("Common", 2, "Move Character Backwards", 0x53, Everywhere),
        new("Common", 3, "Move Character Left", 0x41, Everywhere),
        new("Common", 4, "Move Character Right", 0x44, Everywhere),
        new("Common", 5, "Rotate Camera Up", 0x49, KeyPlaces.Field),
        new("Common", 6, "Rotate Camera Down", 0x4B, KeyPlaces.Field),
        new("Common", 7, "Rotate Camera Left", 0x4A, KeyPlaces.Field),
        new("Common", 8, "Rotate Camera Right", 0x4C, KeyPlaces.Field),
        new("Common", 9, "Move Cursor Up", 0x26, Everywhere),
        new("Common", 10, "Move Cursor Down", 0x28, Everywhere),
        new("Common", 11, "Move Cursor Left", 0x25, Everywhere),
        new("Common", 12, "Move Cursor Right", 0x27, Everywhere),
        new("Common", 13, "Switch Page List 1 Left", 0x31, Everywhere),
        new("Common", 14, "Switch Page List 1 Right", 0x33, Everywhere),
        new("Common", 15, "Switch Page List 2 Left", 0x51, Everywhere),
        new("Common", 16, "Switch Page List 2 Right", 0x45, Everywhere),
        new("Common", 17, "Confirm", 0x20, Everywhere),
        new("Common", 18, "Cancel/Back", 0x43, Everywhere),
        new("Common", 20, "Travellers' Voices", 0x4E, Everywhere),
        new("Common", 21, "Switch Details/Archetypes", 0x46, Everywhere),
        new("Common", 22, "System Commands", 0x48, Everywhere),
        new("Common", 23, "Log", 0x42, Everywhere),
        new("Event", 1, "Auto Advance", 0x58, KeyPlaces.Dialogue),
        new("Event", 2, "Skip/Fast-Forward", 0x46, KeyPlaces.Dialogue),
        new("Event", 3, "Memorandum", 0xA2, KeyPlaces.Dialogue),
        new("Field", 1, "Access/Interact", 0x45, KeyPlaces.Field),
        new("Field", 2, "Blade-ride", 0x56, KeyPlaces.Field),
        new("Field", 3, "Dash", 0xA0, KeyPlaces.Field),
        new("Field", 4, "Fae Sight", 0x47, KeyPlaces.Field),
        new("Field", 8, "Map", 0x4D, KeyPlaces.Field),
        new("Field", 10, "Reset Camera", 0x30, KeyPlaces.Field),
        new("Dungeon", 1, "Access/Interact", 0x45, KeyPlaces.Field),
        new("Dungeon", 2, "Dodge", 0xA2, KeyPlaces.Field),
        new("Dungeon", 3, "Dash", 0xA0, KeyPlaces.Field),
        new("Dungeon", 4, "Fae Sight", 0x47, KeyPlaces.Field),
        new("Dungeon", 5, "Attack", 0x20, KeyPlaces.Field),
        new("Dungeon", 6, "Engage Squad Battle", 0x56, KeyPlaces.Field),
        new("Dungeon", 8, "Map", 0x4D, KeyPlaces.Field),
        new("Dungeon", 9, "Lock On", 0x52, KeyPlaces.Field),
        new("Dungeon", 10, "Reset Camera", 0x30, KeyPlaces.Field),
        new("Battle", 1, "Use Synthesis", 0x51, KeyPlaces.Battle),
        new("Battle", 2, "Raise Defences", 0x48, KeyPlaces.Battle),
        new("Battle", 3, "Wield Arms", 0x46, KeyPlaces.Battle),
        new("Battle", 4, "Use Skill", 0x45, KeyPlaces.Battle),
        new("Battle", 5, "Tactics/Escape", 0x09, KeyPlaces.Battle),
        new("Battle", 6, "Yield Turn", 0x4E, KeyPlaces.Battle),
        new("Battle", 7, "Analyse", 0x54, KeyPlaces.Battle),
        new("Battle", 8, "Assist", 0x35, KeyPlaces.Battle),
        new("Battle", 10, "Auto-Battle", 0x33, KeyPlaces.Battle),
        new("Battle", 11, "Use Item", 0x52, KeyPlaces.Battle),
    ];

    /// <summary>Each key's live places, the union of its rows'.</summary>
    public static Dictionary<int, KeyPlaces> LiveByKey() =>
        All.GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.Aggregate(KeyPlaces.None, (a, row) => a | row.Places));
}
