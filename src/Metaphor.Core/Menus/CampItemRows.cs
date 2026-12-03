namespace Metaphor.Core.Menus;

/// <summary>Where the camp Item list keeps each row's count (#158). Its choice holds a
/// <c>fw::StaticArray&lt;datItemContents_tag,1536&gt;</c> at <c>+0x47a0</c>, the same row type as battle's item list
/// (<see cref="BattleItemRows"/>): 8-byte rows, an item ID then a second <c>int</c> whose low byte is the count there.
/// The list's row builder <c>0xde0750</c> fills it for the shown tab and copies its rows, in order, into the rows the
/// layout draws, so the cursor's index picks the same row (docs/findings/camp-item-list-rows-hold-item-contents-static.md,
/// game build 548ddc95…, Steam 18330018). That the count is the same low byte here is <c>[NEEDS VERIFICATION]</c> by
/// ear.</summary>
public static class CampItemRows
{
    /// <summary>The list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ItemMenuChoice@ope@ui@app";

    /// <summary>The array's row count, a <c>uint</c>, from the choice.</summary>
    public const int CountOffset = 0x47a8;

    /// <summary>The first row, inline: the array's data slot returns <c>this + 0x10</c>.</summary>
    public const int RowsOffset = 0x47b0;

    /// <summary>One row's bytes: two <c>int</c>s.</summary>
    public const int RowSize = 8;

    /// <summary>The array's capacity, from its type; its rows end at <c>+0x77b0</c>, where the constructor's next fields
    /// start.</summary>
    public const int Capacity = 1536;

    /// <summary>Where row <paramref name="row"/>'s second <c>int</c> is, from the choice, when the array's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? SecondOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= Capacity && row >= 0 && row < rows
            ? RowsOffset + row * RowSize + sizeof(int)
            : null;
}
