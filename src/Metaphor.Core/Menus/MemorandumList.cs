namespace Metaphor.Core.Menus;

/// <summary>The Memorandum list's rows (#1087): its choice keeps the entry number of each row of the tab shown in an
/// array at <c>+0x990</c>, a 32-bit count at <c>+0x998</c>, the numbers 4 bytes each. Read statically on game build
/// 548ddc95… (Steam build 18330018): the choice's row builder walks that array, one row per number
/// (docs/findings/memorandum-list-entry-numbers-static.md). The numbers sit inline from <c>+0x9a0</c>, as the tutorial
/// list's do from its count + 8 (<see cref="TutorialList"/>): the owner-state log of the 2026-12-05 by-ear session
/// showed them there (docs/findings/memorandum-book-id-table-label-hashes.md).</summary>
public static class MemorandumList
{
    /// <summary>The list's choice, by its run-time type name (message log of 2026-12-05).</summary>
    public const string ScreenClass = "GlossaryListChoice@ope@ui@app";

    /// <summary>The rows' count, from the choice.</summary>
    public const int CountOffset = 0x998;

    /// <summary>The first row's entry number, from the choice; each next row 4 bytes on.</summary>
    public const int EntriesOffset = 0x9a0;

    /// <summary>The most rows read: the titles' file holds 273 entries.</summary>
    public const int MaxRows = 273;

    /// <summary>Where row <paramref name="row"/>'s entry number is, from the choice, when the list's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it, so a stale
    /// number from another tab is never read.</summary>
    public static int? EntryOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows ? EntriesOffset + row * 4 : null;
}
