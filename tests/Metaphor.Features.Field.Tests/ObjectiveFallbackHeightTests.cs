using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The exit fallback's and the story guess's targets carry the height their data places them at (#1782), so
/// standing a floor above or below one is neither "Already at the objective" nor the beacon's arrival
/// (<see cref="WaypointRoute.SameFloor"/>). Made-up flags, fields and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveFallbackHeightTests
{
    private const int Map = 7;

    // A floor's height apart: more than WaypointRoute.ReachHeight.
    private const float Floor = 400;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private readonly Dictionary<string, IReadOnlyList<Vector3>> volumes = [];
    private readonly List<FieldDoor> doors = [];
    private StoryTriggers table = StoryTriggers.Empty;
    private bool exitsOn;

    // Map 7 is field f_0001_002 and map 8 f_0001_003.
    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map switch { Map => (1, 2), 8 => (1, 3), _ => null },
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [],
        exits: new ExitFallback(
            new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())),
            () => exitsOn),
        story: new StoryTriggerGuess(table, (a, b) => (a, b) == (1, 2) ? volumes : [], () => true,
            doors: (a, b) => (a, b) == (1, 2) ? doors : []));

    // One exit, collision_002 at (100, y, 100), into map 8.
    private void Exit(float y)
    {
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("collision_002", 100, y, 100));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0, ("collision_002", "fcollision_002"));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [SquirrelMapCallsTests.Exit("fcollision_002", 8, 0)]));
    }

    private static StoryTrigger Trigger(string function, string field = "f_0001_002") =>
        new(function, field, StoryTriggerKind.Collision, function, [0x1166], [], [0x1167], 0x1167);

    // The target asked from a floor below the point at (100, y, 100), and whether standing on its floor arrives.
    private (BeaconTarget? Below, string? OnItsFloor) Ask(float y)
    {
        var below = Guide().Find(Map, new(100, y - Floor, 100, 0)).Target;
        return (below, Guide().Find(Map, new(100, y, 100, 0)).Text);
    }

    [Fact]
    public void TheExitThatLeadsOnHasItsHeight()
    {
        exitsOn = true;
        Exit(2300);

        var (below, there) = Ask(2300);

        Assert.Equal((2300f, FieldExits.TargetName), (below!.Height, below.Unit.Name));
        Assert.Equal(ObjectiveGuide.ArrivedText, there);
    }

    [Fact]
    public void AStoryTriggersVolumeHasItsHeight()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_next")]);
        volumes["Col_next"] = [new(100, 2300, 100)];

        var (below, there) = Ask(2300);

        Assert.Equal((2300f, ObjectiveGuide.TargetName), (below!.Height, below.Unit.Name));
        Assert.Equal(ObjectiveGuide.ArrivedText, there);
    }

    [Fact]
    public void AStoryTriggersDoorHasItsHeight()
    {
        table = new(0x1165, 0x1170, [new("door", "f_0001_002", StoryTriggerKind.Door, "door_0003", [0x1166], [], [0x1167], 0x1167)]);
        doors.Add(new(new(100, 2300, 100), null, 8, "door_0003"));

        var (below, there) = Ask(2300);

        Assert.Equal((2300f, FieldExits.TargetName), (below!.Height, below.Unit.Name));
        Assert.Equal(ObjectiveGuide.ArrivedText, there);
    }

    [Fact]
    public void TheExitTowardTheStorysNextFieldHasItsHeight()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_there", field: "f_0001_003")]);
        Exit(2300);

        var (below, there) = Ask(2300);

        Assert.Equal((2300f, FieldExits.TargetName), (below!.Height, below.Unit.Name));
        Assert.Equal(ObjectiveGuide.ArrivedText, there);
    }
}
