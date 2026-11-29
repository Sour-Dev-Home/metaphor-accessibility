namespace Metaphor.Core;

/// <summary>The session probes' reads behind <see cref="CaptureLines"/> (#1061), taking the hook layer's memory reads
/// as functions so they are tested here. Debug builds only: no Release assembly calls this type
/// (<c>Rules.DebugOnlyTypes</c> in the architecture tests).</summary>
public static class CaptureReads
{
    /// <summary>#937: the battle item list's line for the choice at <paramref name="owner"/> with row
    /// <paramref name="focus"/> focused, or null when either word at <see cref="CaptureLines.BattleItemRowsOffset"/>
    /// is unreadable. The rows are read only when <see cref="CaptureLines.BattleItemRowCount"/> gives a count, so the
    /// read is bounded by <see cref="CaptureLines.MaxBattleItemRows"/>.</summary>
    public static string? BattleItems(long owner, int focus, Func<long, long?> readPointer, Func<long, byte[], bool> readBytes)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readBytes);
        if (readPointer(owner + CaptureLines.BattleItemRowsOffset) is not { } begin ||
            readPointer(owner + CaptureLines.BattleItemRowsEndOffset) is not { } end)
        {
            return null;
        }
        var rows = CaptureLines.BattleItemRowCount(begin, end) is { } count
            ? new byte[count * CaptureLines.BattleItemRowSize]
            : [];
        if (rows.Length > 0 && !readBytes(begin, rows))
        {
            rows = [];
        }
        return CaptureLines.BattleItems(owner, focus, begin, end, rows);
    }
}

/// <summary>#935's session probe: passes each read of a unit's archetype bytes through unchanged, and hands
/// <paramref name="capture"/> a <see cref="CaptureLines.Archetypes"/> line when that unit's read differs from its last.
/// The Equipment character list's R3 is the only reader (<c>MemberRanks</c>), so a line follows a press. The bytes are
/// the ones <see cref="ArchetypeRank"/> reads, from unit <c>+0x94</c> (docs/findings/menu-values-party-unit-static.md,
/// section 6, game build 548ddc95…, Steam 18330018), <c>[NEEDS VERIFICATION]</c> until the session reads them. Debug
/// builds only (<c>Rules.DebugOnlyTypes</c>).</summary>
public sealed class ArchetypeCapture(IUnitArchetypes inner, Action<string> capture) : IUnitArchetypes
{
    private readonly InputStateChanges changes = new();

    /// <inheritdoc/>
    public int LastUnit => inner.LastUnit;

    /// <inheritdoc/>
    public byte[]? Read(int unit)
    {
        var bytes = inner.Read(unit);
        var line = CaptureLines.Archetypes(unit, bytes ?? []);
        if (changes.Changed(unit.ToString(System.Globalization.CultureInfo.InvariantCulture), line))
        {
            capture(line);
        }
        return bytes;
    }
}
