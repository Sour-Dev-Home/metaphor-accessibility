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

    [Fact]
    public void AnUnreadableFlagKeepsATriggerShutAndNoneOpenIsNoNext()
    {
        var table = Table(Trigger("a", needsOff: [0x300], sets: [0x102], step: 0x102));

        Assert.Empty(table.Next(_ => null));
        Assert.Empty(StoryTriggers.Empty.Next(Flag));
    }

    private StoryTriggerGuess Guess(StoryTriggers table, Dictionary<string, IReadOnlyList<Vector3>>? volumes,
        IRoutePlanner? routes = null) =>
        new(table, (a, b) => (a, b) == (1, 2) ? volumes : new Dictionary<string, IReadOnlyList<Vector3>>(), () => on, routes);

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

        Assert.Null(Guess(door, []).Pick(7, (1, 2), Vector3.Zero, Flag));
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
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.sln")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("no repository root");
    }

    // Routes whose corners are given per target.
    private sealed class Planner(Func<Vector3, Vector3[]> corners) : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => new(RouteOutcome.Found, corners(target), "");
    }
}
