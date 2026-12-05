using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The objective key with the story guess (#652): where the area has no waypoint or marker for the objective,
/// it guides to the next story trigger, or the exit toward its field; waypoints and markers still win, and with no open
/// trigger the key works as before. Made-up flags, fields and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveStoryGuessTests
{
    private const int Map = 7;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private readonly List<ObjectiveWaypoint> waypoints = [];
    private readonly Dictionary<string, IReadOnlyList<Vector3>> volumes = [];
    private StoryTriggers table = StoryTriggers.Empty;

    // Map 7 is field f_0001_002 and map 8 f_0001_003; the conversion is x = px, z = py.
    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map switch { Map => (1, 2), 8 => (1, 3), _ => null },
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(0, 0, 1, 1) }), waypoints,
        exits: new ExitFallback(
            new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())),
            () => false),
        story: new StoryTriggerGuess(table, (a, b) => (a, b) == (1, 2) ? volumes : [], () => true,
            doors: (a, b) => (a, b) == (1, 2) ? doors : []));

    private readonly List<FieldDoor> doors = [];

    private static StoryTrigger Trigger(string function, string field = "f_0001_002", int step = 0x1167) =>
        new(function, field, StoryTriggerKind.Collision, function, [0x1166], [], [step], step);

    private static FieldPose At(float x, float z) => new(x, 10, z, 0);

    [Fact]
    public void WithNoMarkerTheNextStoryTriggerIsTheTarget()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_next"), Trigger("Col_later", step: 0x1169)]);
        volumes["Col_next"] = [new(500, 0, 600)];
        volumes["Col_later"] = [new(10, 0, 10)];

        var target = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((500f, 600f, ObjectiveGuide.TargetName), (target.X, target.Z, target.Name));
        Assert.Contains(" story=Col_next@(500,600)", Guide().Describe("key", Map, At(0, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public void AWaypointOrAMarkerWinsOverTheGuess()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_next")]);
        volumes["Col_next"] = [new(500, 0, 600)];
        waypoints.Add(new("f_0001_002", 1, 4000, 5000));

        Assert.Equal((4000f, 5000f), (Guide().Find(Map, At(0, 0)).Target!.Unit.X, Guide().Find(Map, At(0, 0)).Target!.Unit.Z));

        waypoints.Clear();
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((700, 800, 4, 1));

        Assert.Equal((700f, 800f), (Guide().Find(Map, At(0, 0)).Target!.Unit.X, Guide().Find(Map, At(0, 0)).Target!.Unit.Z));
    }

    [Fact]
    public void WithNoOpenTriggerTheKeyWorksAsBefore()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_done", step: 0x1166)]);
        volumes["Col_done"] = [new(500, 0, 600)];

        Assert.Equal(ObjectiveGuide.NoPointsText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void ADoorTriggerIsGuidedToAtItsDoorAndAsTheExitWhenItLeavesTheMap()
    {
        table = new(0x1165, 0x1170, [new("door", "f_0001_002", StoryTriggerKind.Door, "door_0003", [0x1166], [], [0x1167], 0x1167)]);
        doors.Add(new(new(300, 0, 400), null, Map, "door_0003"));

        var inside = Guide().Find(Map, At(0, 0)).Target!.Unit;
        doors[0] = doors[0] with { ToMap = 8 };
        var leaving = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((300f, 400f, ObjectiveGuide.TargetName), (inside.X, inside.Z, inside.Name));
        Assert.Equal((300f, 400f, FieldExits.TargetName), (leaving.X, leaving.Z, leaving.Name));
    }

    [Fact]
    public void ANextTriggerElsewhereGuidesToTheExitTowardItsField()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_there", field: "f_0001_003")]);
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("collision_001", 100, 0, 100), ("collision_002", 900, 0, 900));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0, ("collision_001", "fcollision_001"), ("collision_002", "fcollision_002"));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [SquirrelMapCallsTests.Exit("fcollision_001", 9, 0), SquirrelMapCallsTests.Exit("fcollision_002", 8, 0)]));

        var target = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, 900f, FieldExits.TargetName), (target.X, target.Z, target.Name));
    }
}
