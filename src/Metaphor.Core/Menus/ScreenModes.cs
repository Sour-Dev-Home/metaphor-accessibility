namespace Metaphor.Core.Menus;

// Issue #210: the hook layer reads the field this names, kept here so it is tested without the game.

/// <summary>Where a choice that serves more than one list with one cursor keeps which list is shown: the offset of a
/// 32-bit field in the choice object, which the hook layer reads with each cursor input
/// (<see cref="CursorInput.Mode"/>). Which screen has which is its <see cref="CursorScreens"/> rule's (#1397).</summary>
public static class ScreenModes
{
    /// <summary><c>TitleChoice</c> serves the title menu and its System submenu (Settings, Credits) with one cursor
    /// manager. Its field at <c>+0x4a8</c> is 1 on the title menu and 2 in the submenu, on game build 548ddc95…: the
    /// decide handler (<c>0xe2c620</c>) writes 2 at <c>0xe2cd46</c> before handing the submenu's list to the layout, and 1
    /// at <c>0xe2c8b9</c> before handing back the title's (docs/findings/title-names-voice-tutorials-static.md). Those
    /// values in a running game are <c>[NEEDS VERIFICATION]</c>: the by-ear check of #210.</summary>
    public const int TitleChoiceModeOffset = 0x4a8;

    /// <summary><c>BTL_ItemSelect</c>, battle's item list, serves its tabs with one cursor manager. Its field at
    /// <c>+0x44b8</c> is the tab shown, from 0, on game build 548ddc95…: its setup writes it and steps it modulo the tab
    /// count (docs/findings/battle-item-list-tab-index-static.md, #851). Its values in a running game are
    /// <c>[NEEDS VERIFICATION]</c>: the cursor records' <c>mode=</c> in a dev-mode session.</summary>
    public const int BattleItemTabOffset = 0x44b8;

    /// <summary><c>EquipMenuItemList</c>, the Equipment item list, keeps the position of its shown sort key at
    /// <c>+0x420</c> on game build 548ddc95…: the sort input's handler (<c>0xdcd390</c>) steps it by one either way modulo
    /// the key count at <c>+0x3f0</c>, and the sort reads it (<c>0xdca5b0</c>, <c>0xdcc420</c>)
    /// (docs/findings/equipment-item-list-sort-fields-static.md, #1368). A change means the rows were reordered. Its
    /// values in a running game, whether a cursor record follows the sort input or only the next move carries the new
    /// position, and which on-screen key each position shows, are <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int EquipItemSortOffset = 0x420;

    /// <summary>The mode of a shared cursor with no screen class (<see cref="CursorReads.CursorHeld"/>, #1997) while the
    /// game holds it: the list shows, and the D-pad doesn't move on it. The Akademeia's study page opens so, and its
    /// skills button frees the cursor (docs/findings/study-page-holds-its-skill-cursor.md).</summary>
    public const int CursorHeld = 1;

    /// <summary>The mode of a shared cursor with no screen class while it moves (#1997).</summary>
    public const int CursorFree = 0;
}
