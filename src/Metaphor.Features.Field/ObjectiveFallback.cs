using System.Globalization;
using System.Numerics;

namespace Metaphor.Features.Field;

/// <summary>Where the objective key guides when the field has no marker for the objective (#1215): the exit that leads
/// on, from the field's script-hit exits, while <paramref name="IsOn"/> (the testing setting) says so.</summary>
/// <param name="Exits">Each field's script-hit exits.</param>
/// <param name="IsOn">Whether the fallback is on, read on each press.</param>
/// <param name="Lifts">The lifts that lead to other maps (#2224), offered beside the exits; none when null.</param>
/// <param name="Rides">The ferry rides that lead to other maps (#2440), offered beside the exits; none when null.
/// </param>
public sealed record ExitFallback(
    FieldExitSource Exits, Func<bool> IsOn, FieldLifts? Lifts = null, FerryRides? Rides = null);

/// <summary>Where the objective key guides when the field has no waypoint or marker for the objective
/// (<see cref="ObjectiveGuide"/>): with the story guess on, its trigger here, the volume here that starts the dungeon's
/// next stage (<see cref="DungeonStages"/>, #2022) or the exit toward the field holding the next triggers (#652); else,
/// with the exit fallback on, the exit that leads on (#1215), preferring one into a field with a marker for the row
/// (<paramref name="marked"/>: field <c>a, b</c>, row) or, with <paramref name="ahead"/>, a later row's field by the
/// look-ahead rule (#1593). A story guess between several places plans its routes through <paramref name="run"/>, off
/// the game's thread (#2040).</summary>
internal sealed class ObjectiveFallback(
    ExitFallback? exits, StoryTriggerGuess? story, ObjectiveFieldIndex? ahead, Func<int, bool?> storyFlag,
    Func<IReadOnlyList<MainMissionRow>?> objectives, Func<int, (int A, int B)?> fieldOf, Func<int, int, int, bool> marked,
    Func<Func<BeaconTarget>, Task<BeaconTarget>> run)
{
    /// <summary>Whether the exit fallback is there and its setting on.</summary>
    public bool ExitsOn => exits is { } fallback && fallback.IsOn();

    /// <summary>Starts reading field <paramref name="file"/>'s story triggers, and its exits while either part is on.</summary>
    public void Poll((int A, int B) file)
    {
        story?.Poll(file.A, file.B);
        if (exits is { } fallback && (fallback.IsOn() || story?.IsOn() == true))
        {
            _ = fallback.Exits.For(file.A, file.B);
        }
    }

    /// <summary>Whether the story guess, while on, has a next trigger on map <paramref name="map"/>'s field
    /// <paramref name="file"/> (#2421): a main-story step here, which a side dungeon's guidance leaves to it.</summary>
    public bool StoryTriggerHere(int map, (int A, int B) file) =>
        story?.Places(map, file, storyFlag)?.Any(place => place.Trigger is not null) == true;

    /// <summary>The story guess's answer, else the exit fallback's, or null to say what is said without them. The story
    /// guess plans routes only with <paramref name="route"/>, and then only in the answer's
    /// <see cref="ObjectiveAnswer.Choice"/>.</summary>
    public ObjectiveAnswer? Answer(int map, (int A, int B) file, FieldPose pose, int row, bool route) =>
        StoryAnswer(map, file, pose, route) ?? ExitAnswer(map, file, pose, row);

    /// <summary>The dev-mode log's part: " exits=collision_002->151/0@(9409,2300,-19199)[done 0x292e=0 open]" with the
    /// fallback: "off" with its setting off, "loading" or "unreadable"; with lifts on, " lifts=" and the lifts here
    /// (#2224), and with rides on, " rides=" and the rides here (#2440); then " leadsOn=&lt;volume&gt;" or "none" with a
    /// pose and a row; then " story=" and the guess's record with the story guess, and " stage=" and the dungeon's next stage
    /// here while it is on.</summary>
    public string Describe(int? map, (int A, int B)? file, FieldPose? pose, int? row) =>
        Exits(file, map, pose, row) +
        (story is null ? "" : " story=" + story.Describe(map, file, pose is { } p ? new(p.X, p.Y, p.Z) : null, storyFlag)) +
        (file is { } at && pose is { } from && Stage(at, from) is { } stage ? string.Create(CultureInfo.InvariantCulture,
            $" stage={stage.Volume}->0x{stage.Flag:x}@({stage.X:0},{stage.Y:0},{stage.Z:0})") : "");

    // With the fallback on (#1215): the exit that leads on, "loading" while the field's exits are read, or null to say
    // what is said without it.
    private ObjectiveAnswer? ExitAnswer(int map, (int A, int B) file, FieldPose pose, int row)
    {
        if (exits is not { } fallback || !fallback.IsOn())
        {
            return null;
        }
        if (fallback.Exits.For(file.A, file.B) is not { } found)
        {
            return fallback.Exits.Loading(file.A, file.B) ? new(null, ObjectiveGuide.LoadingText) : null;
        }
        var lifts = Lifts(map);
        var rides = Rides(map);
        if (LeadingOn([.. found, .. lifts, .. rides], map, pose, row) is not { } exit)
        {
            return null;
        }
        return GuideOn(pose, exit, lifts, rides);
    }

    // The lifts here that lead to other maps (#2224), with their setting on; none without.
    private IReadOnlyList<FieldExit> Lifts(int map) => exits?.Lifts?.From(map, storyFlag) ?? [];

    // The ferry rides here that lead to other maps (#2440), with their setting on; none without.
    private IReadOnlyList<FieldExit> Rides(int map) => exits?.Rides?.From(map) ?? [];

    // To the way on: a lift's or a ride's own target and line, else the exit's.
    private ObjectiveAnswer GuideOn(
        FieldPose pose, FieldExit way, IReadOnlyList<FieldExit> lifts, IReadOnlyList<FieldExit> rides) =>
        lifts.Contains(way) ? GuideToLift(pose, way)
        : rides.Contains(way) ? GuideToUse(pose, way, FerryRides.TargetName, exits!.Rides!.Here(way.To.Map))
        : Guide(pose, new(way.X, way.Y, way.Z), FieldExits.TargetName);

    // As Guide, to a lift toward exit.To's map: at it, the lift's own line (FieldLifts.Here) instead of AtExitText.
    private ObjectiveAnswer GuideToLift(FieldPose pose, FieldExit lift) =>
        GuideToUse(pose, lift, FieldLifts.TargetName, exits!.Lifts!.Here(lift.To.Map));

    // To a way on the player must use, named name, saying here on reaching it.
    private static ObjectiveAnswer GuideToUse(FieldPose pose, FieldExit way, string name, string here)
    {
        var place = new Vector3(way.X, way.Y, way.Z);
        var target = Target(place, name) with { Arrival = here };
        return At(pose, place) ? ObjectiveAnswer.Arrived(target) : new(target, null);
    }

    // "Already at the objective", or at the exit that leads on, when the player is at the place on its floor (#1782), else the beacon's target there,
    // with the place's height as its floor. Every place here has a height from the game's data: an exit's and a
    // collision trigger's is its .hit volume's position at +0x44 (FieldExits.ParseHits, TriggerVolumeSource;
    // docs/findings/field-script-hit-exits-name-their-destination-static.md: on its floor, not its box's middle, in both
    // volumes there: collision_000 at y 499.9 with the player's start at 498.6, collision_002 at 2299.6 with the arrival
    // point beside it at 2280.2, though each box is at least 800 on every side), a door trigger's its scene-layout position (FieldDoor.At;
    // docs/findings/field-door-positions-static.md). That a volume's position is on its floor for every volume is
    // [NEEDS VERIFICATION: by ear].
    private static ObjectiveAnswer Guide(FieldPose pose, Vector3 place, string name) =>
        At(pose, place) ? ObjectiveAnswer.Arrived(Target(place, name)) : new(Target(place, name), null);

    private static bool At(FieldPose pose, Vector3 place) => WaypointRoute.SameFloor(pose, place.Y) &&
        Beacon.Arrived(Math.Sqrt(ObjectiveGuide.Ground(pose, place.X, place.Z)), inReach: false);

    private static BeaconTarget Target(Vector3 place, string name) =>
        new(new FieldUnit(FieldKind.Person, place.X, place.Y, place.Z, name), null, place.Y);

    private static string NameOf(StoryPick pick) => pick.Exit ? FieldExits.TargetName : ObjectiveGuide.TargetName;

    // The place to guide to depends on a route to each (#2040): the flags and the pose are read already, and the pick
    // plans off the game's thread. The target has a name at once when every place would be called the same and the player
    // is at none.
    private ObjectiveAnswer Choose(StoryTriggerGuess guess, int map, FieldPose pose, IReadOnlyList<StoryPick> places)
    {
        var name = NameOf(places[0]);
        var named = places.All(place => NameOf(place) == name && !At(pose, place.Place));
        return new(null, null, new BeaconChoice(named ? name : null, wanted =>
        {
            var pick = guess.Nearest(map, new(pose.X, pose.Y, pose.Z), places, route: true, wanted);
            return Target(pick.Place, NameOf(pick));
        }, run));
    }

    // With the story guess on (#652): its trigger here (a door into another map named as the exit), else the volume
    // here that starts the dungeon's next stage (#2022), else the open exit into a field holding the next triggers; null
    // to fall back to the current behaviour.
    private ObjectiveAnswer? StoryAnswer(int map, (int A, int B) file, FieldPose pose, bool route)
    {
        StoryPick? pick = null;
        if (story is { } guess && guess.Places(map, file, storyFlag) is { } places)
        {
            if (route && guess.PlansRoutes(places))
            {
                return Choose(guess, map, pose, places);
            }
            pick = guess.Nearest(map, new(pose.X, pose.Y, pose.Z), places, route: false);
        }
        if (pick is { Trigger: not null })
        {
            return Guide(pose, pick.Place, NameOf(pick));
        }
        if (Stage(file, pose) is { } stage)
        {
            return Guide(pose, new(stage.X, stage.Y, stage.Z), ObjectiveGuide.TargetName);
        }
        if (pick is null)
        {
            return null;
        }
        bool Toward(int to) => fieldOf(to) is { } next && pick.Toward.Contains(MapIconPoints.FieldName(next.A, next.B));
        // An exit through a shared function (#2023) only toward a trigger that sets a flag: it may lead back.
        bool Usable(FieldExit exit) => !exit.Shared || (fieldOf(exit.To.Map) is { } next &&
            pick.Setting?.Contains(MapIconPoints.FieldName(next.A, next.B)) == true);
        // A lift (#2224) or a ferry ride (#2440) names the maps it goes to, so it needs no setter to count.
        var lifts = Lifts(map);
        var rides = Rides(map);
        if (exits?.Exits.For(file.A, file.B)?.Where(Usable).Concat(lifts).Concat(rides).ToList() is not { } found ||
            !found.Any(exit => FieldExits.IsOpen(exit, storyFlag) && Toward(exit.To.Map)) ||
            FieldExits.LeadingOn(found, map, pose.X, pose.Z, storyFlag, Toward) is not { } leads)
        {
            return null;
        }
        return GuideOn(pose, leads, lifts, rides);
    }

    // The volume here that starts the dungeon's next stage (#2022), with the story guess on and once the field is read.
    private DungeonStage? Stage((int A, int B) file, FieldPose pose) =>
        story?.IsOn() == true && exits?.Exits.Stages(file.A, file.B) is { } stages
            ? DungeonStages.Next(stages, storyFlag, pose.X, pose.Z)
            : null;

    // The open exit that leads on (FieldExits.LeadingOn), preferring one into a field with a marker for the row, else by
    // the look-ahead rule (#1593) a later row's target; markers are read on the first ask, so it holds from the next.
    private FieldExit? LeadingOn(IReadOnlyList<FieldExit> found, int map, FieldPose pose, int row)
    {
        bool Marked(int to) => fieldOf(to) is { } next && marked(next.A, next.B, row);
        var later = ahead is null || found.Any(exit => Marked(exit.To.Map)) ? null : ahead.Later(row, objectives());
        // A later row's field may lie behind the player, so an exit through a shared function (#2023) doesn't count for it.
        var usable = later is null ? found : found.Where(exit => !exit.Shared);
        return FieldExits.LeadingOn(usable, map, pose.X, pose.Z, storyFlag, later is null ? Marked
            : to => fieldOf(to) is { } next && later.Contains(MapIconPoints.FieldName(next.A, next.B)));
    }

    // " exits=..." with the fallback (#1215), as Describe says; nothing without it.
    private string Exits((int A, int B)? file, int? map, FieldPose? pose, int? row)
    {
        if (exits is not { } fallback)
        {
            return "";
        }
        var found = fallback.IsOn() && file is { } asked ? fallback.Exits.For(asked.A, asked.B) : null;
        var state = !fallback.IsOn() ? "off" : file is not { } at ? "no field"
            : found is not null ? FieldExits.Describe(found, storyFlag)
            : fallback.Exits.Loading(at.A, at.B) ? "loading" : "unreadable";
        var lifts = fallback.Lifts is { IsOn: true } && map is { } here ? Lifts(here) : null;
        var rides = fallback.Rides is { IsOn: true } && map is { } on ? Rides(on) : null;
        var leads = found is not null && map is { } id && pose is { } where && row is { } current
            ? " leadsOn=" +
                (LeadingOn([.. found, .. lifts ?? [], .. rides ?? []], id, where, current)?.Volume ?? "none")
            : "";
        return " exits=" + state + (lifts is null ? "" : " lifts=" + FieldExits.Describe(lifts)) +
            (rides is null ? "" : " rides=" + FieldExits.Describe(rides)) + leads;
    }
}
