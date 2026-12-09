namespace Metaphor.Core;

/// <summary>The prompt type the game hands its action prompt to a person with (#949), read as <c>fldNpc::vf3</c>
/// (<c>0x67d020</c>) picks it on game build 548ddc95… (Steam build 18330018): for kind 0 (<c>int +0x3630</c>) the
/// <c>int +0x254</c> of row <c>int +0x3638</c> of the field database's table at <c>fldDatabase+0x10950</c>; for kind 6
/// the <c>int +0x34</c> of row <c>int +0x3658</c> of the table at <c>fldDatabase+0x10bb8</c>; 0 for every other kind and
/// for a value of -1. A row is <c>[[table+0x8] + n×8]</c>, or <c>[table+0x58]</c> for -1 (<c>0x58e2f0</c>, as
/// <see cref="GatherPoint"/>'s). 0 is the talk prompt; that any other type is "Check" is [NEEDS VERIFICATION]
/// (docs/findings/field-npc-prompt-type-static.md).</summary>
public static class NpcPrompt
{
    /// <summary>The person's NpcID kind.</summary>
    public const int KindOffset = 0x3630;
    /// <summary>The talk prompt's type, which every kind but 0 and 6 is handed.</summary>
    public const int Talk = 0;
    /// <summary>The listen prompt's type (overhearing, #1455), inferred: by ear 2026-12-03 on Sunlumeo Street (Debug,
    /// main c793b913, game build 548ddc95…, Steam 18330018) every person the nearby log listed as "Something to
    /// examine" logged <c>prompt=4</c>, and two people said that way in reach showed "Listen" on screen, but no prompt
    /// was logged for those two. That 4 is "Listen", and no "Check", is [NEEDS VERIFICATION]
    /// (docs/findings/field-npc-prompt-type-static.md); the reach callout's dev-mode log prints it.</summary>
    public const int Listen = 4;

    // Per kind: where the person keeps its row, the table in the field database, and the row's type.
    private static (int Row, int Table, int Type)? Source(int kind) => kind switch
    {
        0 => (0x3638, 0x10950, 0x254),
        6 => (0x3658, 0x10bb8, 0x34),
        _ => null,
    };

    /// <summary>The prompt type of the person at <paramref name="unit"/>, through the field database at
    /// <paramref name="database"/>, or null when unread.</summary>
    public static int? Read(long unit, long? database, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (readInt32(unit + KindOffset) is not { } kind)
        {
            return null;
        }
        if (Source(kind) is not { } source)
        {
            return Talk;
        }
        if (database is not { } db || readInt32(unit + source.Row) is not { } index ||
            DatabaseRows.Row(db + source.Table, index, readPointer) is not { } address ||
            readInt32(address + source.Type) is not { } type)
        {
            return null;
        }
        return type == -1 ? Talk : type;
    }

    /// <summary>Whether a person with prompt <paramref name="type"/> is something to check rather than talk or listen
    /// to.</summary>
    public static bool IsCheck(int? type) => type is { } value && value != Talk && value != Listen;

    /// <summary>Whether a person with prompt <paramref name="type"/> is one to listen to (overhear) rather than talk to.
    /// </summary>
    public static bool IsListen(int? type) => type == Listen;
}
