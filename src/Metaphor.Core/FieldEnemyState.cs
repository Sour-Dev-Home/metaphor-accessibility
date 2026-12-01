using System.Globalization;

namespace Metaphor.Core;

// Issues #649, #693 and #696: what the nearby list's Debug log record adds for each field enemy, so a session can tell which
// AI state index is which behaviour and what a field strike does to HP. Read on game build 548ddc95 (Steam 18330018)
// in the shared Ghidra project; none of it is confirmed in a running game yet
// (docs/findings/field-enemy-strikes-and-notice-static.md, docs/findings/field-enemy-awareness-static.md).

/// <summary>A field enemy's AI state and HP as log text. The controller <c>[enemy+0x3110]</c> holds the current state
/// index as a <c>u16</c> at <c>+0x2e8</c> (<c>fldCharaCtrl_Enemy::vf4</c>, <c>0x658bc0</c>) and the requested one at
/// <c>+0x2ec</c> with its pending byte at <c>+0x2ee</c> (<c>0x656230</c>); the HP is the <c>u32</c> at
/// <c>[enemy+0x34e0]+0xc</c> (<c>fldChara::vf14</c>, <c>0x645110</c>, through <c>0x3e60f0</c>), which
/// <c>FldEnemyIsDead</c> (<c>0x8dc240</c>) tests against 0.</summary>
public static class FieldEnemyState
{
    /// <summary>The enemy's controller pointer.</summary>
    public const int ControllerOffset = 0x3110;
    /// <summary>The enemy's stats block pointer.</summary>
    public const int StatsOffset = 0x34e0;
    /// <summary>The controller's current state index, the low half of this int.</summary>
    public const int CurrentStateOffset = 0x2e8;
    /// <summary>The controller's requested state index (low half) and pending byte (third byte).</summary>
    public const int RequestedStateOffset = 0x2ec;
    /// <summary>The stats block's current HP.</summary>
    public const int HpOffset = 0xc;

    /// <summary>The enemy at <paramref name="enemy"/> as <c>aiState=8 aiNext=30 aiPending=1 hp=42</c>, each part
    /// <c>?</c> when unreadable.</summary>
    public static string Describe(long enemy, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        int? current = null, next = null, pending = null, hp = null;
        if (readPointer(enemy + ControllerOffset) is { } controller && controller != 0)
        {
            current = readInt32(controller + CurrentStateOffset) & 0xffff;
            if (readInt32(controller + RequestedStateOffset) is { } requested)
            {
                next = requested & 0xffff;
                pending = (requested >> 16) & 0xff;
            }
        }
        if (readPointer(enemy + StatsOffset) is { } stats && stats != 0)
        {
            hp = readInt32(stats + HpOffset);
        }
        return string.Create(CultureInfo.InvariantCulture,
            $"aiState={Text(current)} aiNext={Text(next)} aiPending={Text(pending)} hp={Text(hp)}");
    }

    /// <summary>The enemy at <paramref name="enemy"/>'s current AI state index, and the requested one while its pending
    /// byte is set (#649's awareness cue); each null when unreadable or, for the request, not pending.</summary>
    public static (int? State, int? Requested) Ai(long enemy, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (readPointer(enemy + ControllerOffset) is not { } controller || controller == 0)
        {
            return (null, null);
        }
        var current = readInt32(controller + CurrentStateOffset) & 0xffff;
        var requested = readInt32(controller + RequestedStateOffset) is { } value && ((value >> 16) & 0xff) != 0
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
        var zone = new byte[SightZoneLength];
        if (readPointer(enemy + ControllerOffset) is not { } controller || controller == 0 ||
            !readBytes(controller + SightZoneOffset, zone))
        {
            return null;
        }
        float At(int offset) => BitConverter.ToSingle(zone, offset);
        var radius = At(0x30);
        return radius > 0 && float.IsFinite(radius)
            ? new EnemySight(At(0x00), At(0x04), At(0x08), At(0x10), At(0x18), radius, At(0x34))
            : null;
    }

    /// <summary>Zone 1 of the enemy's sight on its controller: origin, forward and axis vectors (16 bytes each), then
    /// the radius and half-angle floats (docs/findings/field-enemy-sight-zones-static.md).</summary>
    public const int SightZoneOffset = 0x1c0;

    /// <summary>How many bytes of the zone <see cref="Sight"/> reads.</summary>
    public const int SightZoneLength = 0x38;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}

/// <summary>A field enemy's sight zone 1 (#693), as plain values: the game's own sector test (<c>0x13eb400</c>) sees a
/// point whose distance across the ground from (<paramref name="X"/>, <paramref name="Z"/>) is at most
/// <paramref name="Radius"/> and whose direction is at most <paramref name="HalfAngle"/> radians off the forward
/// (<paramref name="ForwardX"/>, <paramref name="ForwardZ"/>), the test skipped when the angle is 2π or more
/// (docs/findings/field-enemy-sight-sector-angle-static.md). The zone's axis is taken as up: every logged one was.
/// </summary>
/// <param name="X">The zone's origin, in the field's units.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its other ground axis.</param>
/// <param name="ForwardX">The enemy's flattened facing, as the zone holds it.</param>
/// <param name="ForwardZ">Its other ground axis.</param>
/// <param name="Radius">How far it sees.</param>
/// <param name="HalfAngle">How far either side of its facing it sees, in radians.</param>
public readonly record struct EnemySight(
    float X, float Y, float Z, float ForwardX, float ForwardZ, float Radius, float HalfAngle);
