using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The field reads with each door that has no name and no label from memory given the label our released
/// chapters' data holds for the door standing there (#1619, #2186, <see cref="FieldLinks.Doors"/>), only while
/// <see cref="ExamineFeature.DoorDestinations"/> is on: the door's own <c>.doortbl</c> label, else the
/// <c>MapName.msg</c> label of the map its script loads, when that is another map. <see cref="GameNamesGate"/>, outside
/// this one, then says it as "Door to" that place; a door the data doesn't place, or places with neither, stays "Door".
/// The data's doors are on game build 548ddc95… (Steam build 18330018; docs/findings/field-door-positions-static.md).
/// Testing until a by-ear session hears the names.</summary>
/// <param name="inner">The reads to name.</param>
/// <param name="fieldOf">The data's field that a map id loads, or null.</param>
/// <param name="mapNameHash">The <c>MapName.msg</c> label hash of a map id, or null.</param>
/// <param name="on">Whether doors are given the data's labels, read on each read.</param>
public sealed class DoorDestinationsGate(
    IFieldReads inner, Func<int, FieldLinks?> fieldOf, Func<int, string?> mapNameHash, Func<bool> on) : IFieldReads
{
    /// <summary>How far, in world units, a door in memory may stand from the data's door: the three checked doors
    /// matched to 0.1.</summary>
    public const float Within = 50;

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Label(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Label(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    /// <summary>The label hash a placed <paramref name="door"/> on map <paramref name="map"/> is named by: its own, else
    /// its script's map's name when that isn't <paramref name="map"/>; null for neither.</summary>
    public static string? KeyOf(FieldDoor door, int map, Func<int, string?> mapNameHash)
    {
        ArgumentNullException.ThrowIfNull(mapNameHash);
        return door.Label ?? (door.ToMap is { } to && to != map ? mapNameHash(to) : null);
    }

    private FieldView Label(FieldView view)
    {
        if (!view.Units.Any(Unnamed) || !on() || view.MapId is not { } map || fieldOf(map) is not { } field ||
            field.Doors.Count == 0)
        {
            return view;
        }
        return view with
        {
            Units = [.. view.Units.Select(unit => Unnamed(unit) &&
                field.DoorAt(new Vector3(unit.X, unit.Y, unit.Z), Within) is { } door &&
                KeyOf(door, map, mapNameHash) is { } key ? unit with { NameKey = key } : unit)],
        };
    }

    private static bool Unnamed(FieldUnit unit) => unit.Says == NearbyKind.Door && unit.Name is null && unit.NameKey is null;
}
