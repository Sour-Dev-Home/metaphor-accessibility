namespace Metaphor.Core;

/// <summary>A field enemy's AI state and sight zone, read in every build (#1704): the enemy awareness cue (#649) and the
/// enemy drone (#693, a pulse then) passed by ear on 2026-12-05 (run 3) and ship on, so players read them too. The offsets are
/// <see cref="FieldEnemyState"/>'s, compiled in as constants, so nothing outside dev mode calls that logger; they
/// were read on game build 548ddc95 (Steam 18330018) in the shared Ghidra project
/// (docs/findings/field-enemy-strikes-and-notice-static.md, docs/findings/field-enemy-sight-zones-static.md).</summary>
public static class FieldEnemyReads
{
    /// <summary>The enemy at <paramref name="enemy"/>'s current AI state index, and the requested one while its pending
    /// byte is set (#649's awareness cue); each null when unreadable or, for the request, not pending.</summary>
    public static (int? State, int? Requested) Ai(long enemy, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (readPointer(enemy + FieldEnemyState.ControllerOffset) is not { } controller || controller == 0)
        {
            return (null, null);
        }
        var current = readInt32(controller + FieldEnemyState.CurrentStateOffset) & 0xffff;
        var requested = readInt32(controller + FieldEnemyState.RequestedStateOffset) is { } value &&
            ((value >> 16) & 0xff) != 0
            ? value & 0xffff
            : (int?)null;
        return (current, requested);
    }

    /// <summary>The enemy at <paramref name="enemy"/>'s sight zone 1 (#693), read through <paramref name="readBytes"/>
    /// from its controller; null when the controller or the zone can't be read, or the zone has no radius yet.
    /// </summary>
    public static EnemySight? Sight(long enemy, Func<long, long?> readPointer, Func<long, byte[], bool> readBytes)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readBytes);
        var zone = new byte[FieldEnemyState.SightZoneLength];
        if (readPointer(enemy + FieldEnemyState.ControllerOffset) is not { } controller || controller == 0 ||
            !readBytes(controller + FieldEnemyState.SightZoneOffset, zone))
        {
            return null;
        }
        float At(int offset) => BitConverter.ToSingle(zone, offset);
        var radius = At(0x30);
        return radius > 0 && float.IsFinite(radius)
            ? new EnemySight(At(0x00), At(0x04), At(0x08), At(0x10), At(0x18), radius, At(0x34))
            : null;
    }
}
