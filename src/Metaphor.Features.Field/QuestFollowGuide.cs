using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Where O leads while a quest is followed (#2240, <see cref="FollowedQuest"/>), in place of the story's
/// objective: in a side dungeon, for the accepted quest's target, the side dungeons' guide's way
/// (<see cref="SideDungeonGuide"/>); else the step's nearest place on this field; else the nearest open exit or placed
/// door into a field the step is on; else the step said, "not in this area", where the travel map's objective key leads
/// on (<see cref="ObjectivePlaces"/>). A step that leads nowhere, such as a follower's rank-up, says so. Null while no
/// quest is followed, so the story's guidance is untouched then.</summary>
/// <param name="follow">The quest followed.</param>
/// <param name="fieldOf">Each map's field file numbers.</param>
/// <param name="exits">Each field's script-hit exits, null while they load.</param>
/// <param name="doors">Each field's placed doors, null for none.</param>
/// <param name="storyFlag">The live story flags, for the exits' open state.</param>
/// <param name="side">The side dungeons' guide, or null.</param>
/// <param name="loading">Whether a field's exits are still being read; never when null.</param>
public sealed class QuestFollowGuide(
    FollowedQuest follow, Func<int, (int A, int B)?> fieldOf, Func<int, int, IReadOnlyList<FieldExit>?> exits,
    Func<int, int, IReadOnlyList<FieldDoor>?> doors, Func<int, bool?> storyFlag, SideDungeonGuide? side = null,
    Func<int, int, bool>? loading = null)
{
    /// <summary>Said after the step when nothing on this field leads toward it.</summary>
    public const string ElsewhereText = "not in this area";

    private readonly FollowedQuest follow = follow ?? throw new ArgumentNullException(nameof(follow));
    private readonly Func<int, (int A, int B)?> fieldOf = fieldOf ?? throw new ArgumentNullException(nameof(fieldOf));
    private readonly Func<int, int, IReadOnlyList<FieldExit>?> exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly Func<int, int, IReadOnlyList<FieldDoor>?> doors = doors ?? throw new ArgumentNullException(nameof(doors));
    private readonly Func<int, bool?> storyFlag = storyFlag ?? throw new ArgumentNullException(nameof(storyFlag));

    /// <summary>The followed quest.</summary>
    public FollowedQuest Follow => follow;

    /// <summary>Ahead of a press, with the map <paramref name="map"/> read now: reads the followed quest's state
    /// (<see cref="FollowedQuest.Poll"/>) and, while one is followed, starts reading the field's exits.</summary>
    public void Poll(int? map)
    {
        follow.Poll(map);
        if (follow.Followed is not null && map is { } id && fieldOf(id) is { } file)
        {
            _ = exits(file.A, file.B);
        }
    }

    /// <summary>O's answer for the followed quest on map <paramref name="map"/> from <paramref name="pose"/>, or null
    /// while none is followed.</summary>
    public ObjectiveAnswer? Find(int? map, FieldPose pose)
    {
        if (follow.Step() is not { } step)
        {
            return null;
        }
        if (!step.Leads)
        {
            return new(null, Sentence(step.Said));
        }
        if (map is not { } id || fieldOf(id) is not { } file)
        {
            return ObjectiveAnswer.NotRead;
        }
        var from = new Vector3(pose.X, pose.Y, pose.Z);
        if (step.Target && side?.Target(id, file, from) is { } way)
        {
            return Guide(pose, way, step.Name);
        }
        var field = MapIconPoints.FieldName(file.A, file.B);
        if (step.Spots.Where(spot => spot.Field == field).Select(spot => spot.At).ToList() is { Count: > 0 } here)
        {
            return Guide(pose, here.MinBy(at => Vector3.DistanceSquared(at, from)), step.Name);
        }
        bool Toward(int to) => to != id && fieldOf(to) is { } next && step.Fields.Contains(MapIconPoints.FieldName(next.A, next.B));
        var found = exits(file.A, file.B);
        var ways = (found ?? []).Where(exit => Toward(exit.To.Map) && FieldExits.IsOpen(exit, storyFlag))
            .Select(exit => new Vector3(exit.X, exit.Y, exit.Z))
            .Concat((doors(file.A, file.B) ?? []).Where(door => door.ToMap is { } to && Toward(to)).Select(door => door.At))
            .ToList();
        if (ways.Count > 0)
        {
            return Guide(pose, ways.MinBy(at => Vector3.DistanceSquared(at, from)), FieldExits.TargetName);
        }
        return found is null && loading?.Invoke(file.A, file.B) == true
            ? new(null, ObjectiveGuide.LoadingText)
            : new(null, Sentence($"{step.Said}, {ElsewhereText}"));
    }

    private static ObjectiveAnswer Guide(FieldPose pose, Vector3 place, string name)
    {
        var target = new BeaconTarget(new FieldUnit(FieldKind.Person, place.X, place.Y, place.Z, name), null, place.Y);
        return WaypointRoute.SameFloor(pose, place.Y) &&
            Beacon.Arrived(Math.Sqrt(ObjectiveGuide.Ground(pose, place.X, place.Z)), inReach: false)
                ? ObjectiveAnswer.Arrived(target)
                : new(target, null);
    }

    private static string Sentence(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
