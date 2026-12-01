namespace Metaphor.Core.Menus;

/// <summary>Where battle's item list keeps each row's count (#937). The list's choice holds an array at
/// <see cref="CaptureLines.BattleItemArrayOffset"/> of 8-byte rows, an item ID then a second <c>int</c>
/// (docs/findings/battle-item-list-rows-hold-item-ids-static.md). The 2026-11-30 capture (Debug, main 53c3c73b, game
/// build 548ddc95…, Steam 18330018; docs/findings/battle-item-list-rows-hold-item-ids-static.md, "The count")
/// read the shown count in the low bits of that second <c>int</c>: 0x0B for 11, 0x00720006 for 6, 0x006D0006 for 6.
/// </summary>
public static class BattleItemRows
{
    /// <summary>The list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "BTL_ItemSelect@ope@ui@app";

    /// <summary>Where row <paramref name="row"/>'s second <c>int</c> is, from the choice, when the array's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? SecondOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= CaptureLines.BattleItemCapacity && row >= 0 && row < rows
            ? CaptureLines.BattleItemRowsOffset + row * CaptureLines.BattleItemRowSize + sizeof(int)
            : null;

    /// <summary>Where row <paramref name="row"/>'s item ID (its first <c>int</c>) is, from the choice, under the same
    /// bounds as <see cref="SecondOffset"/> (#1272).</summary>
    public static int? IdOffset(int row, int? count) =>
        SecondOffset(row, count) is { } second ? second - sizeof(int) : null;

    /// <summary>The count a row's second <c>int</c> shows: its low byte, <c>[NEEDS VERIFICATION]</c> against its low 16
    /// bits (needs a count above 255, if the game allows one) and for what the high bits hold.</summary>
    public static int CountOf(int second) => second & 0xff;
}
