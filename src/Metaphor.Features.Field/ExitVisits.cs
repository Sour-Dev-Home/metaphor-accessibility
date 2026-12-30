using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>Marks the doors and exits the player goes through (#2169) in <see cref="VisitedExits"/>, polled on each
/// read of the keys while the area overview is on. When the map id changes, the door or exit standing within
/// <see cref="LeaveWithin"/> of where the player last roamed freely on the old map is the one they left by; once free roam
/// has settled on the new map, the one within <see cref="ArriveWithin"/> of where they stand is the one they came in
/// by. A map change with the player away from every door (a fast travel, a story warp, loading a save) marks nothing;
/// one started within <see cref="LeaveWithin"/> of a door, such as a fast travel opened beside it, marks it
/// (how often: [NEEDS VERIFICATION] by ear). Each map's doors are read once, after free roam has held for
/// <see cref="SettleMilliseconds"/> on that map, counted from the map change even when free roam never read false: right
/// after a load the units' positions read 0 or 3000 for about a second
/// (docs/raw-sources/field-nearby-session6-2026-11-17.md). The unit lists hold every unit of the map, not only those
/// near the player (same source), so the read finds every door. Whether a battle changes the map id, and so could mark
/// a door the player only stood by, is [NEEDS VERIFICATION]. Writes map ids and whether a mark was new to the dev log,
/// nothing else. An exit that is no door (#2526, <see cref="Exits"/>) is marked when no door was: the one between the two
/// maps nearest the player, within <see cref="AreaExits.UsedWithin"/> of the one left by; the way back from there is
/// marked however far it is, as a script may set the player down well past it.</summary>
/// <param name="field">The field reads.</param>
/// <param name="visited">Where the doors gone through are kept.</param>
/// <param name="on">Whether the area overview is on, read on each poll; off, nothing is read.</param>
/// <param name="milliseconds">The clock.</param>
/// <param name="log">The dev log, or null.</param>
/// <param name="names">Names a read view, as the nearby list does (<see cref="NamesTable.Apply"/>), so an exit the names
/// table calls one counts; none when null.</param>
public sealed class ExitVisits(
    IFieldReads field, VisitedExits visited, Func<bool> on, Func<long> milliseconds, Action<string>? log = null,
    Func<FieldView, FieldView>? names = null)
{
    /// <summary>How near, in game units, the player's last free-roam spot must be to the door they left by: 3 steps,
    /// the doors' longest reach (<see cref="Nearby.ReachLimit"/>, 300).</summary>
    public const double LeaveWithin = 300;

    /// <summary>How near, in game units, the player must stand to the door they came in by, once free roam settles: 6
    /// steps, as the game may walk them a little way in first. [NEEDS VERIFICATION] by ear.</summary>
    public const double ArriveWithin = 600;

    /// <summary>How long free roam must hold on a map before its doors are read.</summary>
    public const long SettleMilliseconds = 2000;

    /// <summary>The exits that aren't doors; none when null.</summary>
    public AreaExits? Exits { get; init; }

    private readonly Lock gate = new();
    private long? roamingSince;
    private int? map;
    private bool cameIn;
    // The map left by an exit that is no door, until the way back is marked.
    private int? cameFrom;
    private IReadOnlyList<FieldUnit>? doors;
    private FieldPose? last;

    /// <summary>One poll: follows the map and the player, and marks a door gone through.</summary>
    public void Poll()
    {
        lock (gate)
        {
            if (!on())
            {
                (map, cameIn, cameFrom, doors, last, roamingSince) = (null, false, null, null, null, null);
                return;
            }
            if (field.MapId() is not { } now)
            {
                return;
            }
            if (now != map)
            {
                if (map is { } old && last is { } spot && doors is { } left)
                {
                    cameIn = Mark(old, left, spot, LeaveWithin, "left");
                    cameFrom = !cameIn && MarkExit(old, now, spot, AreaExits.UsedWithin, "left") ? old : null;
                }
                else
                {
                    (cameIn, cameFrom) = (false, null);
                }
                (map, doors, last, roamingSince) = (now, null, null, null);
                Exits?.Prepare(now);
            }
            if (!field.InFreeRoam())
            {
                roamingSince = null;
                return;
            }
            var at = milliseconds();
            roamingSince ??= at;
            if (field.ReadPose() is not { } pose)
            {
                return;
            }
            if (doors is null)
            {
                if (at - roamingSince < SettleMilliseconds)
                {
                    return;
                }
                if (field.ReadArea() is not { } view || view.MapId is { } read && read != now)
                {
                    return;
                }
                doors = [.. (names is null ? view : names(view)).Units.Where(IsDoor)];
                Exits?.Prepare(now);
                if (cameIn)
                {
                    Mark(now, doors, pose, ArriveWithin, "came");
                }
                else if (cameFrom is { } from)
                {
                    MarkExit(now, from, pose, double.PositiveInfinity, "came");
                }
            }
            last = pose;
        }
    }

    /// <summary>Whether <paramref name="unit"/> is a door or exit, as the nearby list says it.</summary>
    public static bool IsDoor(FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Says is NearbyKind.Door or NearbyKind.Exit;
    }

    // Marks the door of `on` nearest `spot` within `within`; true when there was one, so the next map's arrival counts.
    private bool Mark(int on, IReadOnlyList<FieldUnit> all, FieldPose spot, double within, string how)
    {
        var nearest = all.Select(door => (Door: door, Distance: Distance(door, spot)))
            .Where(pair => pair.Distance <= within).OrderBy(pair => pair.Distance).Select(pair => pair.Door)
            .FirstOrDefault();
        if (nearest is null)
        {
            return false;
        }
        Keep(on, nearest.X, nearest.Z, how);
        return true;
    }

    // Marks the exit of map `on` that leads to map `to` near `spot`; true when there was one.
    private bool MarkExit(int on, int to, FieldPose spot, double within, string how)
    {
        if (Exits?.Between(on, to, spot.X, spot.Z, within) is not { } exit)
        {
            return false;
        }
        Keep(on, exit.X, exit.Z, how);
        return true;
    }

    private void Keep(int on, float x, float z, string how)
    {
        var added = visited.Mark(on, x, z);
        log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"exit visit {how} map={on} new={added}"));
    }

    private static double Distance(FieldUnit door, FieldPose spot)
    {
        var dx = door.X - spot.X;
        var dz = door.Z - spot.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }
}
