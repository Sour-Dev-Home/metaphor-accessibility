namespace Metaphor.Core.Menus;

/// <summary>The <c>int</c> a screen shows of its own, in its choice (#1087), which the cursor hook reads on each input
/// as <see cref="CursorInput.Shown"/>; its change alone is a value change. On game build 548ddc95… (Steam build
/// 18330018): docs/findings/memorandum-entry-page-and-brightness-level.md.</summary>
public static class ShownValues
{
    /// <summary>The Brightness screen's level, 12 neutral: stepped one per slider press in the owner-state log of the
    /// 2026-12-07 by-ear session.</summary>
    public const int BrightnessLevelOffset = 0x3e0;

    /// <summary>A Memorandum entry's choice, by its run-time type name (message log of 2026-12-05).</summary>
    public const string MemorandumEntryClass = "GlossaryChoice@ope@ui@app";

    /// <summary>The page a Memorandum entry shows, 1 the first: its page turn steps it within the entry's page count.
    /// Static reading only; the run-time value is <c>[NEEDS VERIFICATION]</c>, which
    /// <see cref="OwnerStates.MemorandumEntry"/> logs.</summary>
    public const int MemorandumPageOffset = 0x3f8;
}
