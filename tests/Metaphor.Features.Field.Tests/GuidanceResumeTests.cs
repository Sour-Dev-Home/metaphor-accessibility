using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>Guidance carrying on by itself after the game took control (#2073): the keys, the objective, the nearby list,
/// the beacon and auto-walk wired together. Made-up maps, flags and names.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceResumeTests
{
    private const int KeyO = 0x4F;
    private const int KeyK = 0x4B;
    private const int KeyY = 0x59;
    private const int KeyH = 0x48;
    private const int KeyOpenBracket = 0xDB;
    private const string Start = "Guiding to the objective";
    private const string Again = "Guiding to the objective again";
    private const string Off = "Guidance off. Press O for the next step";
    private static readonly string[] AtExit = ["Guiding to the exit that leads on", "Reached the exit that leads on"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly Ground field = new();
    private readonly Planner planner = new();
    private readonly List<string> log = [];
    private readonly HashSet<int> flags = [0x1166];
    private readonly HashSet<FieldFeature> off = [FieldFeature.Compass];
    private readonly List<FreeRow> free = [];
    private readonly List<ObjectiveWaypoint> waypoints =
    [
        new("f_0001_002", 1, 0, 3000), new("f_0001_003", 1, 3000, 0), new("f_0001_002", 2, -3000, 0),
    ];
    private readonly TaskCompletionSource<FieldIconPoints?> markers = new();
    private readonly Dictionary<string, byte[]> archive = [];
    private bool loading;
    private bool liftsOn;
    private bool needsOn;
    private bool running;
    private readonly FieldControls controls;
    private readonly AutoWalk walk;
    private long now = 100_000;

    public GuidanceResumeTests()
    {
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("collision_002", 0, 0, 3000));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0, ("collision_002", "fcollision_002"));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [SquirrelMapCallsTests.Exit("fcollision_002", 8, 0)]));
        var objective = new ObjectiveGuide(
            flag => flags.Contains(flag), () => [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")],
            map => map is >= 7 and <= 10 ? (1, map - 5) : null,
            new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, work => loading ? markers.Task : Task.FromResult(work())),
            FittedMapToWorld.Empty, waypoints,
            exits: new(new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())), () => true,
                new FieldLifts(Lift, () => liftsOn, map => map == 9 ? "Upper Hall" : null)), free: free,
            needs: new StageNeeds(() => Need, () => needsOn, _ => { }));
        var reads = new TimedRunQuietGate(field, () => running);
        controls = new FieldControls(
            () => FieldBindings.Default, feature => !off.Contains(feature), reads,
            new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, cues, () => now, log.Add, objective: objective,
            routes: planner, routeRun: plan => Task.FromResult(plan()));
        walk = new AutoWalk(
            reads, () => controls.GuideBearing, announcer, () => true, () => new WalkBindings(KeyH, 0, 0), () => now,
            start: controls.WalkStart, guiding: () => controls.Guiding, interruptions: () => controls.Interruptions);
        Wait();
    }

    // A lift on map 7 at (3000, 0, 3000), stopping at maps 7 and 9 (field f_0001_004), with no flag (#2224).
    private static readonly FieldMechanisms Lift = FieldMechanisms.Parse("""
        {"format": 1, "build": "test", "unverified": [], "fields": [{"field": "f_0001_002", "maps": [7], "mechanisms": [
          {"kind": "lift", "source": ".gmk", "name": "gimmick_002", "at": [3000.0, 0.0, 3000.0], "area": 0,
           "script": "gimmick/gimmick_0001_002", "function": "gimmick_002",
           "needs": {"flags": [], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": [7, 9]}]}]}
        """);

    private const string Need = """
        {"needs": [{"map": 7, "kind": "lever", "on": ["0x1166"], "off": ["0x3c3d"],
          "things": [{"flag": "0x2d30", "at": [0, 0, 2000]}]}]}
        """;

    // #2410: the arrived line names the need, and is still an arrival when guidance comes back.
    [Fact]
    public void ComingBackWithinReachOfANeededThingSaysSoAndEnds()
    {
        needsOn = true;
        Press(KeyO);
        Assert.Equal(["Guiding to Lever, 1 left"], Said());

        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 2000, 0));

        Assert.Equal("Already at the objective: Lever, 1 left", Said()[^1]);
        Assert.False(controls.Guiding);
    }

    // #2224: with the objective's marker (and, to guide to there, a waypoint) on map 9, O leads to the lift; reaching it says what to choose, auto-walk's key
    // says it again, and guidance carries on once the ride has loaded map 9.
    [Fact]
    public void AtTheLiftItSaysWhatToChooseAndCarriesOnOnTheNextMap()
    {
        OnlyAnExitHere();
        liftsOn = true;
        archive[MapIconPoints.ArchivePath(1, 4, 0)] = MapIconPointsTests.File((5, 5, 4, 1));
        waypoints.Add(new("f_0001_004", 1, 500, 500));
        Press(KeyO);
        Assert.Equal(["Guiding to the lift"], Said());

        field.Pose = new FieldPose(3000, 0, 2950, 0);
        Wait();
        Assert.Equal("Lift here. Interact and choose Upper Hall", Said()[^1]);
        Assert.Equal(new WalkStart(false, "Lift here. Interact and choose Upper Hall"), controls.WalkStart());

        Interrupted(meanwhile: () => field.Map = 9);
        Assert.Equal(Again, Said()[^1]);
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Wait(long milliseconds = Beacon.PollMilliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += Beacon.PollMilliseconds;
            controls.Keys([]);
        }
    }

    private void Press(int key)
    {
        controls.Keys([key]);
        controls.Keys([]);
        Wait();
    }

    // The game takes control for a while and gives it back, and free roam holds.
    private void Interrupted(long milliseconds = 30_000, Action? meanwhile = null)
    {
        field.Roaming = false;
        Wait(milliseconds);
        meanwhile?.Invoke();
        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
    }

    private void Scene() => controls.Observe(new MessageFileCompiled("EN/message/event/e00_000_001.msg", 1, "src"));

    // A second exit to map 8, 3000 to the side.
    private void AnotherExit()
    {
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits(("collision_002", 0, 0, 3000), ("collision_003", 3000, 0, 0));
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0, ("collision_002", "f2"), ("collision_003", "f3"));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [SquirrelMapCallsTests.Exit("f2", 8, 0), SquirrelMapCallsTests.Exit("f3", 8, 0)]));
    }

    // Map 7 without a waypoint: the way on is its exit to map 8, 3000 ahead.
    private void OnlyAnExitHere() => waypoints.RemoveAt(0);

    private void ReachTheExit()
    {
        OnlyAnExitHere();
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 2950, 0);
        Wait();
        Assert.Equal(AtExit, Said());
    }

    private void IntoTheRestArea()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 9);
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);
        Assert.Equal([Start, ObjectiveGuide.NoPointsText], Said());
    }

    private static FieldUnit Chest(float x = 0, float z = 2000, bool opened = false) =>
        new(FieldKind.Chest, x, 0, z, Id: "chest-1", Opened: opened);

    // A battle and a menu look the same to the field: free roam ends and comes back.
    [Theory]
    [InlineData(60_000)]
    [InlineData(3000)]
    public void AfterABattleOrAMenuItSaysSoQueuedAndPlansFromWhereThePlayerStands(long milliseconds)
    {
        Press(KeyO);
        Assert.Equal(1, planner.Plans);

        Interrupted(milliseconds, () => field.Pose = new FieldPose(500, 0, 100, 0));

        Assert.Equal([Start, Again], Said());
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.True(controls.Guiding);
        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(2, planner.Plans);
        Assert.Equal(new Vector3(500, 0, 100), planner.From);
    }

    [Fact]
    public void NothingIsSaidBeforeFreeRoamHasHeld()
    {
        Press(KeyO);
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds - Beacon.PollMilliseconds);

        Assert.Equal([Start], Said());
    }

    [Fact]
    public void AfterASceneItCarriesOnToTheObjectiveTheStoryHasNow()
    {
        Press(KeyO);
        Scene();
        Interrupted(meanwhile: () => flags.Add(0x1167));

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(-3000, 0, 0), planner.To);
    }

    // The scene's file compiles while free roam still reads open: nothing is said over its start.
    [Fact]
    public void ASceneAboutToStartIsNotTalkedOver()
    {
        Press(KeyO);
        Scene();
        Assert.Null(controls.GuideBearing);
        Wait(Beacon.FreeRoamSettleMilliseconds - Beacon.PollMilliseconds);
        Assert.Equal([Start], Said());
        Interrupted();

        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void OnAnotherMapTheObjectiveIsFoundAgainThere()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    // The map can change with free roam still read as open: never the old map's target.
    [Fact]
    public void AMapThatChangesInFreeRoamIsAnInterruptionToo()
    {
        Press(KeyO);
        field.Map = 8;
        Wait();
        Assert.Null(controls.GuideBearing);
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.PollMilliseconds);

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    [Fact]
    public void AnAreaWithNoObjectiveIsSaidOnceAndTheNextMapWithOneCarriesOn()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 9);
        Assert.Equal([Start], Said());
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);
        Assert.Equal([Start, ObjectiveGuide.NoPointsText], Said());
        Assert.False(announcer.Said[^1].Interrupt);
        var sounded = cues.Held.Count;

        Wait(60_000);
        Interrupted();
        // Another area with none on the way says nothing more.
        Interrupted(meanwhile: () => field.Map = 10);
        Wait(20_000);
        Assert.Equal([Start, ObjectiveGuide.NoPointsText], Said());
        Assert.Equal(sounded, cues.Held.Count);
        Assert.True(controls.Guiding);

        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal([Start, ObjectiveGuide.NoPointsText, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
        Assert.NotNull(controls.GuideBearing);
    }

    [Fact]
    public void TheGuideKeyInAnAreaWithNoObjectiveTurnsItOffAndItStaysOff()
    {
        IntoTheRestArea();
        Press(KeyY);
        Assert.Equal("Guidance off", Said().Last());
        Assert.False(controls.Guiding);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, "Guidance off"], Said());
    }

    // Nothing is led to, so the objective key answers instead of turning off what can't be heard (#2111).
    [Fact]
    public void TheObjectiveKeyInAnAreaWithNoObjectiveSaysSoEachTimeAndTheNextMapCarriesOn()
    {
        IntoTheRestArea();
        for (var presses = 1; presses <= 3; presses++)
        {
            Press(KeyO);
            Assert.Equal([Start, .. Enumerable.Repeat(ObjectiveGuide.NoPointsText, 1 + presses)], Said());
            Assert.True(announcer.Said[^1].Interrupt);
        }
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal(Again, Said().Last());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
        Press(KeyO);
        Assert.Equal("Guidance off", Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void TheObjectiveKeyGuidesOnceSuchAnAreaHasAnObjective()
    {
        IntoTheRestArea();
        waypoints.Add(new("f_0001_004", 1, 500, 2000));
        Press(KeyO);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, Start], Said());
        Assert.Equal(new Vector3(500, 0, 2000), planner.To);
    }

    // A talk that is no scene gave an objective here: the press finds it, and the poll after it has nothing to add.
    [Fact]
    public void AnObjectiveGivenWhereThePlayerStandsIsSaidOnceWhenTheKeyFindsIt()
    {
        IntoTheRestArea();
        AlmostBack(() => waypoints.Add(new("f_0001_004", 1, 0, 0)));
        Press(KeyO);
        Wait(10_000);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, ObjectiveGuide.ArrivedText], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void AfterThePressAnotherAreaWithNoObjectiveStaysQuiet()
    {
        IntoTheRestArea();
        Scene();
        AlmostBack();
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 10);
        Wait(20_000);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, ObjectiveGuide.NoPointsText], Said());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void AReadThatThrowsOnThePressWhileItWaitsIsAnswered()
    {
        IntoTheRestArea();
        field.PoseThrows = true;
        Press(KeyO);

        Assert.Equal("Can't read the field", Said().Last());
    }

    [Fact]
    public void StartedAgainAfterSuchAnAreaTheNextOneIsSaidToo()
    {
        IntoTheRestArea();
        Press(KeyY);
        Interrupted(meanwhile: () => field.Map = 8);
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 10);
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, "Guidance off", Start, ObjectiveGuide.NoPointsText], Said());
    }

    [Fact]
    public void WhileItWaitsTheSonarKeepsItsVolume()
    {
        Press(KeyO);
        Assert.True(controls.Beeping);
        Interrupted(meanwhile: () => field.Map = 9);
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.True(controls.Guiding);
        Assert.False(controls.Beeping);
    }

    [Fact]
    public void TurnedOffInTheSettingsInAnAreaWithNoObjectiveItEnds()
    {
        IntoTheRestArea();
        off.Add(FieldFeature.GuidanceResume);
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.PollMilliseconds);

        Assert.Equal(Off, Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void ASceneThatGivesAnObjectiveInSuchAnAreaCarriesOnThere()
    {
        IntoTheRestArea();
        Scene();
        Interrupted(meanwhile: () => waypoints.Add(new("f_0001_004", 1, 500, 2000)));

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, Again], Said());
        Assert.Equal(new Vector3(500, 0, 2000), planner.To);
    }

    // The objective is on this map with no way to it from this floor: walking to the right floor changes no map, so a
    // silent wait would never end.
    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    public void AnObjectiveOnAnotherFloorWithNoPathEndsGuidance(int map)
    {
        var beacon = new Beacon(field, cues, announcer, () => now, resumeOn: () => true);
        beacon.Start(
            new BeaconTarget(new(FieldKind.Person, 0, 0, 2000, "the objective"), null),
            new BeaconSource(true, () => true, (_, _) => new(null, ObjectiveGuide.AboveText)));
        foreach (var (roaming, milliseconds) in new[] { (false, 3000), (true, 10_000) })
        {
            field.Roaming = roaming;
            for (var end = now + milliseconds; now < end; now += Beacon.PollMilliseconds)
            {
                beacon.Tick();
            }
            field.Map = map;
        }

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(beacon.Active);
    }

    // Reaching the exit that leads on isn't reaching the objective.
    [Fact]
    public void PastTheExitThatLeadsOnItCarriesOnOnTheNextMap()
    {
        ReachTheExit();
        Interrupted(meanwhile: () => (field.Map, field.Pose) = (8, new FieldPose(0, 0, 0, 0)));
        Wait(10_000);

        Assert.Equal([.. AtExit, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
        Assert.NotNull(controls.GuideBearing);
    }

    [Theory]
    [InlineData(2950)]
    [InlineData(0)]
    public void StayingOnTheMapAfterTheExitIsQuiet(float z)
    {
        ReachTheExit();
        var sounded = cues.Held.Count;
        field.Pose = new FieldPose(0, 0, z, 0);
        Wait(60_000);
        Interrupted();
        Interrupted(60_000);
        Wait(60_000);

        Assert.Equal(AtExit, Said());
        Assert.Equal(sounded, cues.Held.Count);
        Assert.True(controls.Guiding);

        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal([.. AtExit, Again], Said());
    }

    [Fact]
    public void ASceneThatGivesAnObjectiveHereAfterTheExitCarriesOn()
    {
        ReachTheExit();
        Scene();
        Interrupted(meanwhile: () => flags.Add(0x1167));

        Assert.Equal([.. AtExit, Again], Said());
        Assert.Equal(new Vector3(-3000, 0, 0), planner.To);
    }

    [Fact]
    public void TheGuideKeyAtTheExitTurnsItOffAndItStaysOff()
    {
        ReachTheExit();
        Press(KeyY);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal([.. AtExit, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void TheObjectiveKeyAtTheExitSaysSoEachTimeAndFromAwayGuidesBackToIt()
    {
        ReachTheExit();
        Press(KeyO);
        Press(KeyO);
        Assert.Equal([.. AtExit, ObjectiveGuide.AtExitText, ObjectiveGuide.AtExitText], Said());
        Assert.True(controls.Guiding);

        field.Pose = new FieldPose(0, 0, 0, 0);
        Press(KeyO);
        Assert.Equal(AtExit[0], Said().Last());
        Assert.NotNull(controls.GuideBearing);
    }

    // A battle in the exit's reach, before guidance had reached it.
    [Fact]
    public void BackAtTheExitItSaysSoAndCarriesOnOnTheNextMap()
    {
        OnlyAnExitHere();
        Press(KeyO);
        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 2950, 0));
        Assert.Equal([AtExit[0], ObjectiveGuide.AtExitText], Said());

        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal([AtExit[0], ObjectiveGuide.AtExitText, Again], Said());
    }

    [Fact]
    public void WithTheSettingOffTheExitEndsGuidanceAsBefore()
    {
        off.Add(FieldFeature.GuidanceResume);
        ReachTheExit();
        Assert.False(controls.Guiding);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal(AtExit, Said());
    }

    [Fact]
    public void APickedExitEndsWhenReached()
    {
        field.Units = [new(FieldKind.Door, 0, 0, 2000, Id: "exit-1", Called: NearbyKind.Exit)];
        Press(KeyK);
        Press(KeyY);
        field.Pose = new FieldPose(0, 0, 1950, 0);
        Wait();
        Assert.StartsWith("Reached ", Said().Last(), StringComparison.Ordinal);
        Assert.False(controls.Guiding);
    }

    // The walk key while guidance waits: no walk into the wait, and back to the exit from away from it.
    [Fact]
    public void AutoWalkAtTheExitSaysWhyAndFromAwayGuidesBackToIt()
    {
        ReachTheExit();
        Assert.Equal(new WalkStart(false, ObjectiveGuide.AtExitText), controls.WalkStart());
        Assert.True(controls.Guiding);

        field.Pose = new FieldPose(0, 0, 0, 0);
        Assert.Equal(new WalkStart(true, null), controls.WalkStart());
        Assert.Equal([.. AtExit, AtExit[0]], Said());
    }

    // Pressed on the next map before guidance has looked there: the old map's exit doesn't count.
    [Theory]
    [InlineData(0)]
    [InlineData(2950)]
    public void AutoWalkJustPastTheExitWaitsForGuidanceToCarryOn(float z)
    {
        ReachTheExit();
        field.Roaming = false;
        Wait(3000);
        (field.Map, field.Pose, field.Roaming) = (8, new FieldPose(0, 0, z, 0), true);
        Wait();
        Assert.Equal(new WalkStart(true, BeaconChoice.FindingText), controls.WalkStart());
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.PollMilliseconds);

        Assert.Equal([.. AtExit, Again], Said());
    }

    // Which of two exits leads on is by the nearer one.
    [Fact]
    public void AfterOneExitAnotherOnTheSameMapStaysQuiet()
    {
        AnotherExit();
        ReachTheExit();
        field.Pose = new FieldPose(2000, 0, 0, 0);
        Interrupted();
        Wait(30_000);
        field.Pose = new FieldPose(2950, 0, 0, 0);
        Interrupted();

        Assert.Equal(AtExit, Said());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void AutoWalkInAnAreaWithNoObjectiveSaysWhyAndGuidanceStillWaits()
    {
        IntoTheRestArea();

        Assert.Equal(new WalkStart(false, ObjectiveGuide.NoPointsText), controls.WalkStart());
        Assert.True(controls.Guiding);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReadThatThrowsDuringTheWaitIsLoggedAndSaid(bool atExit)
    {
        if (atExit)
        {
            ReachTheExit();
        }
        else
        {
            Press(KeyO);
            field.Roaming = false;
            Wait(3000);
        }
        field.Throws = true;
        Wait();
        field.Throws = false;
        Interrupted();

        Assert.Equal(Off, Said().Last());
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.False(controls.Guiding);
        Assert.Contains(log, line => line.Contains("read failed: InvalidOperationException", StringComparison.Ordinal));
    }

    // A battle, scene or rest area on a map of its own, and back.
    [Fact]
    public void BackOnTheSameMapAPickedThingCarriesOn()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => { field.Map = 9; Wait(1000); field.Map = 7; });

        Assert.Equal("Guiding to Chest again", Said().Last());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void OnAnotherMapAPickedThingEnds()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal(Off, Said().Last());
        Assert.False(controls.Guiding);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APickedThingThatIsOpenedOrGoneEnds(bool opened)
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units = opened ? [Chest(opened: true)] : []);
        Wait(opened ? 0 : Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal(Off, Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void APickedPersonWhoMovedIsFollowedToWhereTheyAre()
    {
        field.Units = [new(FieldKind.Person, 0, 0, 2000, "Testa", Id: "npc-1-1"), new(FieldKind.Person, 100, 0, 2100, Id: "npc-1-2")];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units =
            [new(FieldKind.Person, 900, 0, 900, "Testa", Id: "npc-1-1"), new(FieldKind.Person, 0, 0, 2000, Id: "npc-1-2")]);

        Assert.Equal("Guiding to Testa again", Said().Last());
        Assert.Equal(new Vector3(900, 0, 900), planner.To);
    }

    [Fact]
    public void TheMapCursorsSpotCarriesOn()
    {
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "the map cursor"), null));
        Wait();
        Interrupted();

        Assert.Equal("Guiding to the map cursor again", Said().Last());
    }

    [Fact]
    public void TurnedOffBeforeTheInterruptionItStaysOff()
    {
        Press(KeyO);
        Press(KeyO);
        Scene();
        Interrupted();

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    // Free roam is back, but guidance not yet.
    private void AlmostBack(Action? meanwhile = null)
    {
        field.Roaming = false;
        Wait(3000);
        meanwhile?.Invoke();
        field.Roaming = true;
        Wait();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void APressWhileItComesBackKeepsItOnAndIsAnsweredAtOnce(int presses)
    {
        Press(KeyO);
        AlmostBack(() => flags.Add(0x1167));
        for (var i = 0; i < presses; i++)
        {
            Press(KeyO);
            Assert.Equal(Again, Said().Last());
            Assert.True(announcer.Said[^1].Interrupt);
        }
        Wait(1500);

        // One answer for each press, none for the coming back, and one plan.
        Assert.Equal([Start, .. Enumerable.Repeat(Again, presses)], Said());
        Assert.Equal(new Vector3(-3000, 0, 0), planner.To);
        Assert.Equal(2, planner.Plans);
        Assert.NotNull(controls.GuideBearing);

        Press(KeyO);
        Assert.Equal("Guidance off", Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void APressBeforeTheNewMapIsReadSaysItIsFindingTheWayAndNoAgain()
    {
        waypoints.RemoveAt(1);
        Press(KeyO);
        AlmostBack(() => field.Map = 8);
        Press(KeyO);
        Assert.Equal([Start, BeaconChoice.FindingText], Said());
        // Still not back long after the first press: this one keeps it on too.
        Wait(2000);
        Press(KeyO);
        Assert.True(controls.Guiding);

        waypoints.Add(new("f_0001_003", 1, 3000, 0));
        Wait(2000);
        Assert.Equal([Start, BeaconChoice.FindingText, BeaconChoice.FindingText], Said());
        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(2, planner.Plans);

        Press(KeyO);
        Assert.Equal("Guidance off", Said().Last());
    }

    // A player who hears only "Finding the way" presses again: the answer still comes when it would have, as on the mine's
    // rest area in the virtual walk (#1871), where a press every three seconds was never answered.
    [Fact]
    public void PressingAgainWhileItFindsTheWayDoesNotPutTheAnswerOff()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 9);
        for (var waited = 0L; waited < 2 * Beacon.FindLimitMilliseconds && Said().Last() != ObjectiveGuide.NoPointsText; waited += 3000)
        {
            Press(KeyO);
            Wait(3000);
        }

        Assert.Equal([Start, BeaconChoice.FindingText, BeaconChoice.FindingText, ObjectiveGuide.NoPointsText], Said());
    }

    [Fact]
    public void TheObjectiveAskedForWhileAPickedThingIsSoughtHasItsOwnTimeToBeFound()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Pose = null);
        Wait(Beacon.FindLimitMilliseconds - 1000);
        Press(KeyO);
        Wait(2000);

        Assert.Equal(BeaconChoice.FindingText, Said().Last());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void APressOnAnotherMapHasItsOwnTimeToFindTheWay()
    {
        waypoints.RemoveAt(1);
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 9);
        Wait(Beacon.FindLimitMilliseconds - 1000);
        field.Map = 8;
        Press(KeyO);
        Wait(2000);

        Assert.Equal([Start, BeaconChoice.FindingText], Said());
    }

    // Where it waits with nothing to guide to, a press that sees the time run out would turn it off.
    [Fact]
    public void PressingAgainWhereItWaitsAsksAnewAndDoesNotTurnItOff()
    {
        IntoTheRestArea();
        Interrupted(meanwhile: () => { Scene(); field.Pose = null; });
        Wait(Beacon.FindLimitMilliseconds - 300);
        Press(KeyO);
        Wait(300);
        Press(KeyO);

        Assert.Equal(BeaconChoice.FindingText, Said().Last());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void OnceTheAgainLineIsSaidAPressTurnsItOff()
    {
        Press(KeyO);
        Interrupted();
        Press(KeyO);

        Assert.Equal([Start, Again, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheObjectiveKeyWhileAPickedThingComesBackGuidesToTheObjective(int presses)
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        AlmostBack();
        for (var i = 0; i < presses; i++)
        {
            Press(KeyO);
        }
        Wait(10_000);

        Assert.Equal(Enumerable.Repeat(Start, presses), Said().TakeLast(presses));
        Assert.DoesNotContain("Guiding to Chest again", Said());
        Assert.Equal(new Vector3(0, 0, 3000), planner.To);
    }

    [Fact]
    public void TheObjectiveKeyFindsTheWayWhileTheNewMapsMarkersLoad()
    {
        waypoints.RemoveAt(1);
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        AlmostBack(() => field.Map = 8);
        Press(KeyO);
        Assert.Equal(BeaconChoice.FindingText, Said().Last());

        waypoints.Add(new("f_0001_003", 1, 3000, 0));
        Wait(3000);
        Assert.Equal(BeaconChoice.FindingText, Said().Last());
        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    // The scene gave an objective here, so guidance was coming back; with none it is still the wait, where
    // the objective key answers and the guide key turns it off.
    [Theory]
    [InlineData(KeyO, true, Again)]
    [InlineData(KeyO, false, ObjectiveGuide.NoPointsText)]
    [InlineData(KeyY, false, "Guidance off")]
    public void APressAfterASceneInAnAreaWithNoObjective(int key, bool given, string said)
    {
        IntoTheRestArea();
        Scene();
        AlmostBack(() =>
        {
            if (given)
            {
                waypoints.Add(new("f_0001_004", 1, 500, 2000));
            }
        });
        Press(key);
        Wait(5000);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, said], Said());
        Assert.Equal(key == KeyO, controls.Guiding);
    }

    // Map 8's own exit lies where the player comes out.
    [Fact]
    public void ArrivingAtTheNextMapsExitIsSaidAfterTheLastOne()
    {
        waypoints.RemoveAt(1);
        archive[FieldExits.HitPath(1, 3)] = FieldExitsTests.Hits(("collision_002", 0, 0, 100));
        archive[FieldExits.TablePath(1, 3)] = FieldExitsTests.Table(0, ("collision_002", "f2"));
        archive[FieldExits.ScriptPath(1, 3)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [SquirrelMapCallsTests.Exit("f2", 9, 0)]));
        ReachTheExit();
        Interrupted(meanwhile: () => (field.Map, field.Pose) = (8, new FieldPose(0, 0, 0, 0)));

        Assert.Equal([.. AtExit, ObjectiveGuide.AtExitText], Said());
        Assert.True(controls.Guiding);
    }

    // Map 7's day is free (#2111): nothing leads, not even its exit.
    private void FreeDay()
    {
        OnlyAnExitHere();
        free.Add(new("f_0001_002", 1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnAFreeDayTheObjectiveKeyLeavesAPickedThingsGuidanceOn(bool comingBack)
    {
        FreeDay();
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        if (comingBack)
        {
            AlmostBack();
        }
        Press(KeyO);

        Assert.Equal(ObjectiveFreeTime.Text, Said().Last());
        Wait(10_000);
        Assert.True(controls.Guiding);
        Assert.Equal(new Vector3(0, 0, 2000), planner.To);
        Press(KeyY);
        Assert.Equal("Guidance off", Said().Last());
    }

    [Fact]
    public void OnAFreeDayTheObjectiveKeySaysSoAndStartsNothing()
    {
        FreeDay();
        Press(KeyO);

        Assert.Equal([ObjectiveFreeTime.Text], Said());
        Assert.False(controls.Guiding);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GuidanceBackOnAFreeDayAnswersEachPressAndTheNextMapCarriesOn(bool scene)
    {
        Press(KeyO);
        if (scene)
        {
            Scene();
        }
        Interrupted(meanwhile: FreeDay);
        Assert.Equal([Start, ObjectiveFreeTime.Text], Said());
        Press(KeyO);
        Press(KeyO);
        Interrupted();
        Press(KeyO);
        Assert.Equal([Start, .. Enumerable.Repeat(ObjectiveFreeTime.Text, 4)], Said());

        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal(Again, Said().Last());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    [Fact]
    public void WhenTheDayTurnsFreeTheObjectiveKeyStillStopsItsOwnGuidance()
    {
        Press(KeyO);
        FreeDay();
        Press(KeyO);

        Assert.Equal([Start, "Guidance off"], Said());
    }

    [Fact]
    public void TheGuideKeyKeepsAPickedThingComingBack()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        AlmostBack();
        Press(KeyY);
        Wait(10_000);

        Assert.Single(Said(), "Guiding to Chest again");
        Assert.True(controls.Guiding);
    }

    // The scene hasn't begun, so nothing is coming back yet.
    [Fact]
    public void APressJustBeforeASceneStillTurnsItOff()
    {
        Press(KeyO);
        Scene();
        Press(KeyO);
        Interrupted();

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void APressOnTheMapAfterAnAreaWithNoObjectiveKeepsItOn()
    {
        IntoTheRestArea();
        AlmostBack(() => field.Map = 8);
        Press(KeyO);
        Wait(10_000);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, Again], Said());
        Assert.True(controls.Guiding);
    }

    // A battle there ends, and it is the wait again.
    [Theory]
    [InlineData(KeyO, ObjectiveGuide.NoPointsText)]
    [InlineData(KeyY, "Guidance off")]
    public void APressAfterABattleInAnAreaWithNoObjective(int key, string said)
    {
        IntoTheRestArea();
        AlmostBack();
        Press(key);

        Assert.Equal([Start, ObjectiveGuide.NoPointsText, said], Said());
        Assert.Equal(key == KeyO, controls.Guiding);
    }

    [Fact]
    public void TurnedOffInTheSettingsDuringTheInterruptionItStaysOff()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => off.Add(FieldFeature.ObjectiveGuidance));

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void AReachedTargetDoesNotStartAgain()
    {
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 2950, 0);
        Wait();
        Interrupted();

        Assert.Equal([Start, "Reached the objective"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void SeveralShortInterruptionsInARowSayItOnceAndABattleLaterSaysItAgain()
    {
        Press(KeyO);
        for (var i = 0; i < 5; i++)
        {
            Interrupted(4000);
            Wait(3000);
        }
        Assert.Equal([Start, Again], Said());
        Assert.NotNull(controls.GuideBearing);

        Interrupted(60_000);
        Assert.Equal([Start, Again, Again], Said());
    }

    // A press while free roam still settles starts guidance for the first time, so there is no "again".
    [Fact]
    public void AStartRightAfterAnInterruptionIsNotSaidAgain()
    {
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "Testa"), null));
        Wait();
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait();
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "Testa"), null));
        Wait(5000);

        Assert.Equal(["Guiding to Testa", "Guiding to Testa"], Said());
        Assert.NotNull(controls.GuideBearing);
    }

    [Fact]
    public void WhileTheNewMapsMarkersLoadItWaitsThenCarriesOn()
    {
        waypoints.RemoveAt(1);
        Press(KeyO);
        loading = true;
        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal([Start], Said());
        Assert.True(controls.Guiding);

        waypoints.Add(new("f_0001_003", 1, 3000, 0));
        Wait(Beacon.FindRetryMilliseconds);
        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void ATargetThatStaysUnreadEndsAndSaysSo()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Pose = null);
        Assert.Equal([Start], Said());
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, Off], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void TheTimedRunKeepsItQuietUntilItEnds()
    {
        Press(KeyO);
        Scene();
        running = true;
        Interrupted();
        var sounded = cues.Held.Count;
        Wait(60_000);
        Assert.Equal([Start], Said());
        Assert.Equal(sounded, cues.Held.Count);

        running = false;
        Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
        Assert.Equal([Start, Again], Said());
    }

    // No stick read comes during the interruption, so only the guidance knows of it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoWalkDoesNotMoveThePlayerAgainByItself(bool scene)
    {
        Press(KeyO);
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);
        Assert.NotEqual(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));

        if (scene)
        {
            Scene();
            Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
        }
        else
        {
            Interrupted();
        }

        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));
        Assert.False(walk.Walking);
    }

    // Free roam comes back for a moment between two lines, and the player starts the walk in it.
    [Fact]
    public void AutoWalkStartedBetweenTwoInterruptionsStopsAtTheSecond()
    {
        Press(KeyO);
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait();
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);
        Assert.Equal(BeaconChoice.FindingText, Said().Last());
        Assert.True(walk.Walking);
        Interrupted(3000);

        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));
    }

    [Fact]
    public void BackAtAPickedThingItIsReachedWithoutCuttingALine()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 1900, 0));

        Assert.Equal("Reached Chest", Said().Last());
        Assert.DoesNotContain("Guiding to Chest again", Said());
        Assert.False(announcer.Said[^1].Interrupt);
    }

    [Fact]
    public void BackAtTheObjectiveItSaysSo()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 2950, 0));

        Assert.Equal([Start, ObjectiveGuide.ArrivedText], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void AThingBackAMomentLaterStillCarriesOn()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units = []);
        field.Units = [Chest()];
        Wait(Beacon.FindRetryMilliseconds);

        Assert.Equal("Guiding to Chest again", Said().Last());
    }

    // Things without an object id: the nearest of the kind where it was, unless taken or defeated.
    [Theory]
    [InlineData(FieldKind.Pickup, true, 1, "Guidance off. Press O for the next step")]
    [InlineData(FieldKind.Enemy, false, 0, "Guidance off. Press O for the next step")]
    [InlineData(FieldKind.Enemy, false, 5, "Guiding to Enemy again")]
    public void AThingWithoutAnIdIsKnownByItsPlace(FieldKind kind, bool taken, int hp, string said)
    {
        var thing = new FieldUnit(kind, 0, 0, 1500, Hp: 5);
        field.Units = [thing];
        if (kind == FieldKind.Enemy)
        {
            // Enemies are listed only in their own category (#2460): [ twice, past Examine.
            Press(KeyOpenBracket);
            Press(KeyOpenBracket);
        }
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units =
            [thing with { Z = 1500 + (float)(2 * Beacon.ArrivalDistance) }, thing with { X = 50, Taken = taken, Hp = hp }]);

        Assert.Equal(said, Said().Last());
    }

    [Fact]
    public void APoseLostInFreeRoamIsAnInterruption()
    {
        Press(KeyO);
        field.Pose = null;
        Wait();
        Assert.True(controls.Guiding);
        field.Pose = new FieldPose(0, 0, 0, 0);
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void TurnedOffWhileInterruptedTheSettingEndsIt()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => off.Add(FieldFeature.GuidanceResume));

        Assert.Equal([Start, Off], Said());
        Assert.False(controls.Guiding);
    }

    // With the setting off, as before: a scene ends guidance.
    [Fact]
    public void WithTheSettingOffASceneEndsGuidanceAsBefore()
    {
        off.Add(FieldFeature.GuidanceResume);
        Press(KeyO);
        Scene();
        Assert.False(controls.Guiding);
        Interrupted();

        Assert.Equal([Start, Off], Said());
    }

    // #2054: the game takes control while the player jumps over the break.
    [Fact]
    public void OverACrossingTheRouteGoesOnWithNoLineAndNoSecondPlan()
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        Assert.Equal([Start, Beacon.CrossingText], Said());

        Interrupted(2000, () => field.Pose = new FieldPose(0, 0, 1800, 0));

        Assert.Equal([Start, Beacon.CrossingText], Said());
        Assert.Equal(1, planner.Plans);
        Assert.NotNull(controls.GuideBearing);
    }

    // Over the break by a scene, or after longer than a jump, the story may have moved on.
    [Theory]
    [InlineData(true, 2000)]
    [InlineData(false, 20_000)]
    public void OverACrossingByASceneOrAfterLongItIsLookedForAgain(bool scene, long milliseconds)
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        if (scene)
        {
            Scene();
        }
        Interrupted(milliseconds, () => field.Pose = new FieldPose(0, 0, 1800, 0));

        Assert.Equal([Start, Beacon.CrossingText, Again], Said());
        Assert.Equal(2, planner.Plans);
    }

    [Fact]
    public void AMenuAtACrossingIsAnInterruption()
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        Interrupted(3000);

        Assert.Equal([Start, Beacon.CrossingText, Again], Said());
        Assert.Equal(2, planner.Plans);
    }

    private sealed class Planner : IRoutePlanner
    {
        public int Plans { get; private set; }

        public Vector3 From { get; private set; }

        public Vector3 To { get; private set; }

        public RoutePlan? Route { get; set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            (From, To) = (start, target);
            return Route ?? new(RouteOutcome.Found, [target], "");
        }
    }

    private sealed class Ground : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 7;

        public FieldPose? Pose { get; set; } = new FieldPose(0, 0, 0, 0);

        public IReadOnlyList<FieldUnit> Units { get; set; } = [];

        public bool Throws { get; set; }

        public bool InFreeRoam() => Throws ? throw new InvalidOperationException() : Roaming;

        public FieldView? Read() => Pose is { } at ? new FieldView(at.X, at.Y, at.Z, at.Heading, Units, MapId: Map) : null;

        public int? MapId() => Map;

        public string? PlayerLocks() => null;

        public bool PoseThrows { get; set; }

        public FieldPose? ReadPose() => PoseThrows ? throw new InvalidOperationException() : Pose;
    }
}
