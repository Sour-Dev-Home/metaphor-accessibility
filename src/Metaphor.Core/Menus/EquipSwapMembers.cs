namespace Metaphor.Core.Menus;

/// <summary>The Equipment swap's rows (#1105), "Change whose equipment?": its choice keeps each row's character ID in a
/// <c>fw::StaticArray&lt;datCharacterID,19&gt;</c> at <c>+0x498</c>, a 32-bit count at <c>+0x4a0</c> and 32-bit IDs
/// from <c>+0x4a8</c>, row 0 first. A static reading of game build 548ddc95… (Steam build 18330018), with
/// <c>[NEEDS VERIFICATION]</c> on where the IDs start, and on their being the unit table's numbering that
/// <c>GameNames.Character</c> takes, until a session's owner-state log shows them
/// (docs/findings/equipment-swap-rows-are-character-ids-static.md).</summary>
public static class EquipSwapMembers
{
    /// <summary>The swap's choice, by its run-time type name.</summary>
    public const string ScreenClass = "EquipSwapCharaSelChoice@ope@ui@app";

    /// <summary>The rows' count, from the choice.</summary>
    public const int CountOffset = 0x4a0;

    /// <summary>The first row's character ID, from the choice; each next row 4 bytes on.</summary>
    public const int IdsOffset = 0x4a8;

    /// <summary>The array's capacity: the game's 19 characters.</summary>
    public const int MaxRows = 19;

    /// <summary>The protagonist's character ID in the unit table (docs/findings/menu-values-party-unit-static.md), whose
    /// name the player typed; that the swap uses it too is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int Protagonist = 1;

    /// <summary>Where row <paramref name="row"/>'s character ID is, from the choice, when the list's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? IdOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows ? IdsOffset + row * 4 : null;
}
