namespace Metaphor.Features.Field.Tests;

/// <summary>The exits that aren't doors in the area overview (#2526): named by where they lead, only while open, counted
/// with the doors, and marked visited by going through. Made-up maps, places and positions.</summary>
[Trait("Category", "Unit")]
public sealed class AreaExitsTests
{
    private readonly Dictionary<int, IReadOnlyList<FieldExit>> files = new()
    {
        [2] =
        [
            new("near", 0, 0, 1000, new(1, 0)), new("far", 0, 0, 9000, new(1, 1)), new("hill", -4000, 0, 0, new(3, 0)),
            new("inside", 0, 0, 200, new(2, 5)), new("later", 0, 0, 300, new(4, 0), Requires: 7),
            new("event", 0, 0, 400, new(5, 0), Done: 8),
        ],
        [1] = [new("back", 5000, 0, 0, new(2, 0))],
    };

    private readonly Dictionary<int, bool?> flags = new() { [7] = false, [8] = false };

    private AreaExits Exits() => new(
        map => files.GetValueOrDefault(map), map => map switch { 1 => "Low Street", 3 => "High Square", _ => null },
        flag => flags.GetValueOrDefault(flag));

    [Fact]
    public void TheOpenExitsToOtherMapsAreListedByWhereTheyLead()
    {
        var view = Exits().With(View(new FieldUnit(FieldKind.Door, 0, 0, 500, "Door to a shop")));

        Assert.Equal(
            "Doors and exits: Door to a shop, 5 steps ahead, not visited. " +
            "Exit to Low Street, 2 ways, nearest 10 steps ahead, not visited. " +
            "Exit to High Square, 40 steps right, not visited.",
            AreaOverview.Details(view, _ => false));
        Assert.Equal("This area: 3 doors and exits, none visited.", AreaOverview.Summary(view, _ => false, true));
    }

    [Fact]
    public void AnExitOpensWithItsFlagAndIsNamelessWithoutAPlacesName()
    {
        flags[7] = true;

        Assert.Contains(Exits().With(View()).Units, unit => unit is { Name: null, Says: NearbyKind.Exit, Raw: "later" });
    }

    [Fact]
    public void ExitsStillLoadingAddNothing()
    {
        files.Clear();
        var view = View();

        Assert.Same(view, Exits().With(view));
    }

    // It is walked into, so the prompt's reach words don't fit it.
    [Fact]
    public void AnExitIsNeverInReach()
    {
        var view = Exits().With(View() with { Z = 950 });

        Assert.DoesNotContain("in reach", AreaOverview.Details(view, _ => false), StringComparison.Ordinal);
    }

    [Fact]
    public void WalkingThroughAnExitMarksItAndTheOneBack()
    {
        var game = new Walker { Map = 2, Pose = new(0, 0, 500, 0) };
        var visited = new VisitedExits(null, _ => { });
        long now = 0;
        var visits = new ExitVisits(game, visited, () => true, () => now) { Exits = Exits() };
        void Settle()
        {
            visits.Poll();
            now += ExitVisits.SettleMilliseconds;
            visits.Poll();
        }

        Settle();
        (game.Map, game.Pose) = (1, new(3300, 0, 0, 0));
        Settle();

        Assert.True(visited.Visited(2, 0, 1000));
        Assert.False(visited.Visited(2, 0, 9000));
        Assert.True(visited.Visited(1, 5000, 0));
    }

    [Fact]
    public void AFastTravelFarFromTheExitMarksNothing()
    {
        var game = new Walker { Map = 2, Pose = new(0, 0, -3000, 0) };
        var visited = new VisitedExits(null, _ => { });
        long now = 0;
        var visits = new ExitVisits(game, visited, () => true, () => now) { Exits = Exits() };

        visits.Poll();
        now += ExitVisits.SettleMilliseconds;
        visits.Poll();
        game.Map = 1;
        visits.Poll();

        Assert.False(visited.Visited(2, 0, 1000));
    }

    // Beyond the 60 steps a poll reads as the map settles, then walked to and left by.
    [Fact]
    public void ADoorFarOffWhenTheMapSettledIsMarkedWhenLeftBy()
    {
        var game = new Walker { Map = 2, Far = new(FieldKind.Door, 0, 0, 9000, "Door to an inn") };
        var visited = new VisitedExits(null, _ => { });
        long now = 0;
        var visits = new ExitVisits(game, visited, () => true, () => now);

        visits.Poll();
        now += ExitVisits.SettleMilliseconds;
        visits.Poll();
        game.Pose = new(0, 0, 8900, 0);
        visits.Poll();
        game.Map = 1;
        visits.Poll();

        Assert.True(visited.Visited(2, 0, 9000));
    }

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: 2);

    private sealed class Walker : IFieldReads
    {
        public int Map { get; set; }

        public FieldPose Pose { get; set; }

        public bool InFreeRoam() => true;

        public FieldView? Read() => new(Pose.X, Pose.Y, Pose.Z, 0, [], MapId: Map);

        public FieldUnit? Far { get; init; }

        public FieldView? ReadArea() => Read() is { } view && Far is { } far ? view with { Units = [far] } : Read();

        public int? MapId() => Map;

        public FieldPose? ReadPose() => Pose;
    }
}
