namespace Metaphor.Core.Menus;

/// <summary>The Equipment menu's archetype list (#1917's census), "change archetype": its choice keeps each row as an
/// 8-byte <c>CampEquipArchetypeListLayout::ListInfoItem</c> in a <c>fw::StaticArray</c> of 58 at <c>+0x3e8</c>, a 32-bit
/// count at <c>+0x3f0</c> and items from <c>+0x3f8</c>, each starting with its class ID (32 bits), row 0 first; the
/// character whose list it is sits at <c>+0x5d4</c>. A static reading of game build 548ddc95… (Steam build 18330018),
/// <c>[NEEDS VERIFICATION]</c> live until a session's owner-state log shows them
/// (docs/findings/equipment-archetype-list-rows-static.md).</summary>
public static class EquipArchetypeRows
{
    /// <summary>The list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "EquipMenuClassChange@ope@ui@app";

    /// <summary>The rows' count, from the choice.</summary>
    public const int CountOffset = 0x3f0;

    /// <summary>The first row's class ID, from the choice; each next row 8 bytes on.</summary>
    public const int IdsOffset = 0x3f8;

    /// <summary>Bytes from one row to the next.</summary>
    public const int RowSize = 8;

    /// <summary>The array's capacity, from its type name.</summary>
    public const int MaxRows = 58;

    /// <summary>The character whose archetypes the list shows, from the choice: set from the screen's set-up
    /// argument (<c>vf0</c>) and passed to the archetype lookup (<c>vf14</c>).</summary>
    public const int CharacterOffset = 0x5d4;

    /// <summary>Where row <paramref name="row"/>'s class ID is, from the choice, when the list's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? IdOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows ? IdsOffset + row * RowSize : null;
}
