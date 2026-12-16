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
    private bool storyOn = true;

    // Map 7 is field f_0001_002 and map 8 f_0001_003; the conversion is x = px, z = py.
    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map switch { Map => (1, 2), 8 => (1, 3), _ => null },
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(0, 0, 1, 1) }), waypoints,
        exits: new ExitFallback(
            new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())),
            () => false),
        story: new StoryTriggerGuess(table, (a, b) => (a, b) == (1, 2) ? volumes : [], () => storyOn,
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

    // As f_0153_004's climb (#2022): e_2 sets 0x3c17 and e_3 0x3c18; the row's other triggers are on another field.
    private void Climb()
    {
        table = new(0x1165, 0x1170, [Trigger("Col_there", field: "f_0001_003")]);
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("e_3", 100, 20, 100), ("e_2", 700, 10, 800), ("out", 5000, 0, 5000));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0,
            ("e_3", "fe_3", 0xffff, 0x2b0a), ("e_2", "fe_2", 0xffff, 0x2b08), ("out", "fout", 0xffff, 0xffff));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [Sets("fe_3", 0x3c18, 0x2b0a), Sets("fe_2", 0x2b08, 0x3c17), SquirrelMapCallsTests.Exit("fout", 8, 0)]));
    }

    private static SquirrelMapCallsTests.Function Sets(string name, params int[] flags) => new(name, ["BitOn"],
        [.. flags.SelectMany(flag => new (int, byte)[] { (0, SquirrelMapCallsTests.PrepCallK),
            (flag, SquirrelMapCallsTests.LoadInt), (2, SquirrelMapCallsTests.Call) })]);

    [Fact]
    public void WithNoMarkerTheVolumeThatStartsTheDungeonsNextStageIsTheTarget()
    {
        Climb();
        set.UnionWith([0x3c15, 0x3c16]);

        var target = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((700f, 10f, 800f, ObjectiveGuide.TargetName), (target.X, target.Y, target.Z, target.Name));
        Assert.EndsWith(" stage=e_2->0x3c17@(700,10,800)", Guide().Describe("key", Map, At(0, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheNextStageNeedsNoStoryTriggerButTheSettingOn()
    {
        Climb();
        set.Add(0x3c16);
        table = StoryTriggers.Empty;

        Assert.Equal(700f, Guide().Find(Map, At(0, 0)).Target!.Unit.X);

        storyOn = false;

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void AnExitThroughASharedFunctionLeadsOnlyTowardATriggerThatSetsAFlag()
    {
        // #2023: at 0x117e map 3's exit into f_0001_001, whose Col_Action04 sets nothing, isn't the way to map 157.
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("w_1", 900, 0, 900));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0, ("w_1", "w_1"));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            SquirrelMapCallsTests.Wrapper("DNG_G_callfield", "Func_CallField_MapID"),
            SquirrelMapCallsTests.Exit("w_1", 8, 0, "DNG_G_callfield")));
        var there = Trigger("Col_there", field: "f_0001_003");
        table = new(0x1165, 0x1170, [there]);

        Assert.Equal(900f, Guide().Find(Map, At(0, 0)).Target!.Unit.X);

        table = new(0x1165, 0x1170, [there with { Sets = [] }]);

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void AStoryTriggerHereOrAMarkerWinsOverTheDungeonsNextStage()
    {
        Climb();
        set.Add(0x3c16);
        table = new(0x1165, 0x1170, [Trigger("Col_next")]);
        volumes["Col_next"] = [new(500, 0, 600)];

        Assert.Equal(500f, Guide().Find(Map, At(0, 0)).Target!.Unit.X);

        table = StoryTriggers.Empty;
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((300, 400, 4, 1));

        Assert.Equal(300f, Guide().Find(Map, At(0, 0)).Target!.Unit.X);
    }

    [Theory]
    [InlineData(0x3c15)]
    [InlineData(0x3c18)]
    [InlineData(0x2b08, 0x3c16)]
    public void OnlyAnOpenVolumeSettingTheFlagRightAfterTheTopOneIsANextStage(params int[] flags)
    {
        // Two before it, past both, and one already fired: the exit toward the next trigger's field is left.
        Climb();
        set.UnionWith(flags);

        Assert.Equal((5000f, FieldExits.TargetName),
            (Guide().Find(Map, At(0, 0)).Target!.Unit.X, Guide().Find(Map, At(0, 0)).Target!.Unit.Name));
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
