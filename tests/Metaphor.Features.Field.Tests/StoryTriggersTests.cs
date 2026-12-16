using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The objective key's story guess (#652): the open story triggers by the live flags, the fewest unmet steps
/// first, then the closest by route on the player's field, else the fields holding them. Made-up fields, functions and
/// flags only.</summary>
[Trait("Category", "Unit")]
public sealed class StoryTriggersTests
{
    // Steps 0x100 to 0x105; 0x100 and 0x101 are on.
    private readonly HashSet<int> set = [0x100, 0x101];
    private bool on = true;

    private bool? Flag(int flag) => set.Contains(flag);

    private static StoryTrigger Trigger(string function, string field = "f_0001_002", int[]? needs = null,
        int[]? needsOff = null, int[]? sets = null, int? step = null, StoryTriggerKind kind = StoryTriggerKind.Collision) =>
        new($"collision/{field}:{function}", field, kind, function, needs ?? [], needsOff ?? [], sets ?? [], step);

    private static StoryTriggers Table(params StoryTrigger[] triggers) => new(0x100, 0x105, triggers);

    [Fact]
    public void TheOpenTriggerWithTheFewestUnmetStepsIsNext()
    {
        var table = Table(
            Trigger("needsAnUnsetFlag", needs: [0x102], sets: [0x103], step: 0x103),
            Trigger("alreadyDone", needs: [0x101], sets: [0x101], step: 0x101),
            Trigger("shutByItsDoneFlag", needsOff: [0x100], sets: [0x102], step: 0x102),
            Trigger("later", needs: [0x101], sets: [0x104], step: 0x104),
            Trigger("next", needs: [0x101], needsOff: [0x200], sets: [0x200, 0x102], step: 0x102));

        Assert.Equal(["next"], table.Next(Flag).Select(t => t.Function));
        Assert.Equal((0, 2), (table.Unmet(table.All[4], Flag), table.Unmet(table.All[3], Flag)));
    }

    [Fact]
    public void ATriggerPastItsStepIsShutEvenWhenItSetsNothing()
    {
        var table = Table(Trigger("past", needsOff: [0x300], step: 0x101), Trigger("next", sets: [0x102], step: 0x102));

        Assert.Equal(["next"], table.Next(Flag).Select(t => t.Function));
    }

    [Fact]
    public void APlaceNoRouteReachesLosesToOneARouteDoes()
    {
        var table = Table(Trigger("cutOff", sets: [0x102], step: 0x102), Trigger("reachable", sets: [0x102], step: 0x102));
        var volumes = new Dictionary<string, IReadOnlyList<Vector3>>
        {
            ["cutOff"] = [new(100, 0, 0)],
            ["reachable"] = [new(0, 0, 300)],
        };
        var routes = new Planner(target => target.X == 100 ? [] : [new(0, 0, 300)]);

        Assert.Equal("reachable", Guess(table, volumes, routes).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    // #2054: a place reached only over an action crossing comes after one a plain route reaches, as when it had no
    // route at all, and before one nothing reaches.
    [Theory]
    [InlineData(true, "plain")]
    [InlineData(false, "over")]
    public void APlaceOverACrossingComesBetweenAPlainRouteAndNone(bool plain, string expected)
    {
        var table = Table(
            Trigger("over", sets: [0x102], step: 0x102), Trigger("plain", sets: [0x102], step: 0x102));
        var volumes = new Dictionary<string, IReadOnlyList<Vector3>>
        {
            ["over"] = [new(200, 0, 0)],
            ["plain"] = [new(0, 0, plain ? 900 : 100)],
        };
        var routes = new Planner(target => target.X == 200 || plain ? [target] : [], target => target.X == 200);

        Assert.Equal(expected, Guess(table, volumes, routes).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    [Fact]
    public void AnUnreadableFlagKeepsATriggerShutAndNoneOpenIsNoNext()
    {
        var table = Table(Trigger("a", needsOff: [0x300], sets: [0x102], step: 0x102));

        Assert.Empty(table.Next(_ => null));
        Assert.Empty(StoryTriggers.Empty.Next(Flag));
    }

    private StoryTriggerGuess Guess(StoryTriggers table, Dictionary<string, IReadOnlyList<Vector3>>? volumes,
        IRoutePlanner? routes = null, IReadOnlyList<FieldDoor>? doors = null) =>
        new(table, (a, b) => (a, b) == (1, 2) ? volumes : new Dictionary<string, IReadOnlyList<Vector3>>(), () => on, routes,
            (a, b) => (a, b) == (1, 2) ? doors ?? [] : []);

    [Fact]
    public void ADoorTriggerStandsAtItsDoorAndOneIntoAnotherMapIsAnExit()
    {
        var table = Table(Trigger("door_0001", kind: StoryTriggerKind.Door, sets: [0x102], step: 0x102),
            Trigger("c001", sets: [0x102], step: 0x102));
        var volumes = new Dictionary<string, IReadOnlyList<Vector3>> { ["c001"] = [new(0, 0, 900)] };
        Vector3 door = new(100, 5, 0);

        var inside = Guess(table, volumes, doors: [new(door, null, 7, "door_0001"), new(new(1, 0, 1), null, null, "door_0002")])
            .Pick(7, (1, 2), Vector3.Zero, Flag)!;
        var leaving = Guess(table, volumes, doors: [new(door, null, 9, "door_0001")]).Pick(7, (1, 2), Vector3.Zero, Flag)!;

        Assert.Equal(("door_0001", door, false), (inside.Trigger!.Function, inside.Place, inside.Exit));
        Assert.Equal(("door_0001", door, true), (leaving.Trigger!.Function, leaving.Place, leaving.Exit));
        Assert.Equal("c001", Guess(table, volumes, doors: [new(new(0, 0, 9000), null, 9, "door_0001")])
            .Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    [Fact]
    public void WhileVolumesLoadADoorWaitsForANextVolumeButStandsAlone()
    {
        var doorTrigger = Trigger("door_0001", kind: StoryTriggerKind.Door, sets: [0x102], step: 0x102);
        IReadOnlyList<FieldDoor> doors = [new(new(100, 0, 0), null, null, "door_0001")];

        Assert.Null(Guess(Table(doorTrigger, Trigger("c001", sets: [0x102], step: 0x102)), null, doors: doors)
            .Pick(7, (1, 2), Vector3.Zero, Flag));
        Assert.Equal("door_0001",
            Guess(Table(doorTrigger), null, doors: doors).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    // Run 2026-12-04c run2 (game build 548ddc95, Steam build 18330018): on f_0150_002 at step 0x116e, the first O press
    // stood at (642,-610,-4204) and the play went on through door_0001; e_3's volume centre is the logged exit's.
    [Fact]
    public void TheFortsStepGoesThroughItsDoorByTheShippedData()
    {
        var table = StoryTriggers.Load(Path.Combine(RepoRoot(), "data", "objectives"), _ => { });
        var done = Enumerable.Range(0x1166, 0x116e - 0x1166).ToHashSet();
        var guess = new StoryTriggerGuess(table,
            (a, b) => new Dictionary<string, IReadOnlyList<Vector3>> { ["e_3"] = [new(-10264, 2775, 7091)] }, () => true);

        var pick = guess.Pick(138, (150, 2), new(642, -610, -4204), flag => done.Contains(flag))!;

        Assert.Equal(("door_0001", new Vector3(600, 0, 123.4f), false), (pick.Trigger!.Function, pick.Place, pick.Exit));
    }

    [Fact]
    public void TiesOnTheFieldGoToTheClosestByRoute()
    {
        var table = Table(Trigger("near", sets: [0x102], step: 0x102), Trigger("far", sets: [0x102], step: 0x102));
        var volumes = new Dictionary<string, IReadOnlyList<Vector3>>
        {
            ["near"] = [new(100, 0, 0)],
            ["far"] = [new(0, 0, 300)],
        };
        // The straight-nearer one is behind a wall: its route is 1000 long.
        var routes = new Planner(target => target.X == 100 ? [new(0, 0, 500), new(100, 0, 0)] : [new(0, 0, 300)]);

        Assert.Equal("far", Guess(table, volumes, routes).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
        Assert.Equal("near", Guess(table, volumes).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    [Fact]
    public void ATriggerThatSetsItsStepBeatsANearerOneThatDoesnt()
    {
        // #652: both lead to step 0x102, but only "advances" sets it; "side" is a one-off event on the way.
        var table = Table(Trigger("side", needsOff: [0x300], sets: [0x300], step: 0x102),
            Trigger("advances", needsOff: [0x301], sets: [0x301, 0x102], step: 0x102));
        var volumes = new Dictionary<string, IReadOnlyList<Vector3>>
        {
            ["side"] = [new(100, 0, 0)],
            ["advances"] = [new(0, 0, 3000)],
        };

        Assert.Equal("advances", Guess(table, volumes).Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
        Assert.Equal("advances", Guess(table, volumes, new Planner(target => [target])).Pick(7, (1, 2), Vector3.Zero, Flag)!
            .Trigger!.Function);
        // One no route reaches still loses to one a route does.
        Assert.Equal("side", Guess(table, volumes, new Planner(target => target.Z == 3000 ? [] : [target]))
            .Pick(7, (1, 2), Vector3.Zero, Flag)!.Trigger!.Function);
    }

    // The shipped chapter 1 data (game build 548ddc95, Steam build 18330018): in the mine's f_0151_003 at step 0x1171,
    // e_1 only sets its own done flag and w_2 sets the step; on f_0153_014 at 0x1183, e_1 sets the step and the door
    // doesn't. Made-up positions put the one that doesn't nearer.
    [Theory]
    [InlineData(151, 3, 0x1171, "e_1", "w_2")]
    [InlineData(153, 14, 0x1183, "door_0002", "e_1")]
    public void TheShippedTriggerThatSetsTheStepWins(int a, int b, int step, string side, string advances)
    {
        var table = StoryTriggers.Load(Path.Combine(RepoRoot(), "data", "objectives"), _ => { });
        var done = Enumerable.Range(0x1166, step - 0x1166).ToHashSet();
        Vector3 near = new(100, 0, 0);
        Vector3 far = new(0, 0, 3000);
        var guess = new StoryTriggerGuess(table,
            (_, _) => new Dictionary<string, IReadOnlyList<Vector3>> { [side] = [near], [advances] = [far] }, () => true,
            doors: (_, _) => [new(near, null, null, side)]);

        var pick = guess.Pick(1, (a, b), Vector3.Zero, flag => done.Contains(flag))!;

        Assert.Equal((advances, far), (pick.Trigger!.Function, pick.Place));
    }

    [Fact]
    public void ANextTriggerElsewhereNamesItsField()
    {
        var table = Table(Trigger("away", field: "f_0001_003", sets: [0x102], step: 0x102),
            Trigger("entryHere", kind: StoryTriggerKind.Entry, sets: [0x102], step: 0x102));

        var pick = Guess(table, []).Pick(7, (1, 2), Vector3.Zero, Flag)!;

        Assert.Null(pick.Trigger);
        Assert.Equal(["f_0001_003"], pick.Toward);
    }

    [Fact]
    public void ANextTriggerHereThatCantBePlacedLeavesTheGuessToTheCurrentBehaviour()
    {
        var door = Table(Trigger("door_0001", kind: StoryTriggerKind.Door, sets: [0x102], step: 0x102),
            Trigger("away", field: "f_0001_003", sets: [0x102], step: 0x102));
        var loading = Table(Trigger("c001", sets: [0x102], step: 0x102));

        Assert.Null(Guess(door, [], doors: [new(Vector3.One, null, null, "door_0002")]).Pick(7, (1, 2), Vector3.Zero, Flag));
        Assert.Null(Guess(loading, null).Pick(7, (1, 2), Vector3.Zero, Flag));
    }

    [Fact]
    public void TheGuessIsOffWithItsSetting()
    {
        on = false;
        var guess = Guess(Table(Trigger("c001", sets: [0x102], step: 0x102)), new() { ["c001"] = [Vector3.One] });

        Assert.Null(guess.Pick(7, (1, 2), Vector3.Zero, Flag));
        Assert.Equal("off", guess.Describe(7, (1, 2), Vector3.Zero, Flag));
    }

    [Fact]
    public void TheVolumesJoinTheirRowsFunction()
    {
        var volumes = TriggerVolumeSource.Join([("v1", 1, 2, 3), ("v2", 4, 5, 6), ("v3", 7, 8, 9)],
            new Dictionary<string, HitRow> { ["v1"] = new("c001", null, null), ["v2"] = new("c001", null, null) });

        Assert.Equal([new Vector3(1, 2, 3), new Vector3(4, 5, 6)], volumes["c001"]);
        Assert.Single(volumes);
    }

    [Fact]
    public void TheFileReadsBackAndRefusesWhatBreaksTheSchema()
    {
        var table = StoryTriggers.Parse("""
            { "steps": { "from": "0x100", "to": "0x105" }, "triggers": [
              { "id": "x", "field": "f_0001_002", "kind": "door", "function": "door_0001", "needs": ["0x101"],
                "needsOff": [], "sets": ["0x102"], "step": null } ] }
            """);

        Assert.Equal((0x100, 0x105, StoryTriggerKind.Door, (int?)null), (table.FirstStep, table.LastStep, table.All[0].Kind, table.All[0].Step));
        Assert.Throws<FormatException>(() => StoryTriggers.Parse("""{ "triggers": [] }"""));
        Assert.Throws<FormatException>(() => StoryTriggers.Parse(
            """{ "steps": { "from": "0x100", "to": "0x105" }, "triggers": [ { "id": "x", "field": "f_0001_002", "kind": "npc", "function": "f", "needs": [], "needsOff": [], "sets": [] } ] }"""));
    }

    [Fact]
    public void TheShippedFileReads()
    {
        var problems = new List<string>();

        var table = StoryTriggers.Load(Path.Combine(RepoRoot(), "data", "objectives"), problems.Add);

        Assert.Empty(problems);
        Assert.Equal((0x1166, 0x1193), (table.FirstStep, table.LastStep));
        Assert.NotEmpty(table.All);
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("no repository root");
    }

    // Routes whose corners are given per target.
    private sealed class Planner(Func<Vector3, Vector3[]> corners, Func<Vector3, bool>? crosses = null) : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => new(RouteOutcome.Found, corners(target), "")
        { Crossings = crosses?.Invoke(target) == true ? [new(0, 150)] : [] };
    }
}
