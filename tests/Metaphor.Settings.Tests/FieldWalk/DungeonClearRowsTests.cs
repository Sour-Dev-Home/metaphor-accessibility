namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The waterway's, the temple's (#2350) and chapter 10's dungeon's (#2375) stages and the rows their clear scripts
/// end, 41, 63, 64 and 89, over the committed data (game build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class DungeonClearRowsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    // story-events.json's events that set the waterway's and the temple's first and last dungeon flags and end their last
    // stages, made by docs/findings/story-events-from-scripts-static.md steps 1 and 2 (game build 548ddc95).
    private static readonly StoryTriggerRecord[] Events =
    [
        new("f_0155_003", "entry", "post_fadein_init", [], [0x2d11], [0x2d5b, 0x3c2e, 0x2d11, 0x2cff, 0x2906]),
        new("f_0155_006", "entry", "post_fadein_init", [0x2d03], [], [0x3c3e, 0x2d29]),
        new("f_0155_006", "door", "door_0006", [], [0x2d04],
            [0x2d61, 0x2d62, 0x2d63, 0x2d64, 0x2d04, 0x11a8, 0x2905], Calendar: true),
        new("f_0157_001", "entry", "init", [], [], [0x3c4c]),
        new("f_0157_007", "collision", "e_1", [], [0x2f0a], [0x913, 0x2f0a, 0x11cb], Calendar: true),
        new("f_0161_001", "entry", "init", [], [], [0x3c54]),
        new("f_0161_010", "door", "door_0003", [], [0x3145], [0x3c5f]),
        new("f_0161_010", "door", "door_0002", [], [], [0x3104], Calendar: true),
    ];

    [Fact]
    public void RowFortyOneIsClearedOnlyOnceTheWaterwaysLastStageIsWalked()
    {
        // Row 41's setters are common_D6_clear_yugata's copy in tbox_0157_004 and common_D7_clear_yoru's copies
        // (row-setters.json): the waterway clears it, not the warship, whose stages come after it.
        var walks = Committed.Value;
        RowWalk[] rows = [new(41, 0x11a9, "call", null, false, false, 0, 0, 0, "no field event ends it (call)")];

        var cleared = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.Waterway, 188, true)]));
        var stuck = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.Waterway, 188, false)]));
        var warship = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.Warship, 219, true)]));

        Assert.True(cleared.Reached, cleared.Reason);
        Assert.Equal("dungeon clear", cleared.Reason);
        Assert.Equal(TimeWalks.NotCleared, stuck.Reason);
        Assert.False(warship.Reached);
    }

    [Fact]
    public void ADungeonClearsNoRowBeforeItsLastStagesRow()
    {
        // Row 36's setters are common_D6_clear_yugata copies with schedule_01_07's day_04_yoru (row-setters.json): a
        // chapter 4 calendar row, before the waterway's row 41.
        var rows = Committed.Value.Rows;
        StoryRow Row(int number) => rows.Single(row => row.Row == number);

        Assert.False(Dungeon.Waterway.Clears(Row(36)));
        Assert.True(Dungeon.Waterway.Clears(Row(41)));
        Assert.False(Dungeon.Warship.Clears(Row(41)));
        Assert.True(Dungeon.Warship.Clears(Row(49)));
    }

    [Fact]
    public void RowsSixtyThreeAndSixtyFourAreClearedOnlyOnceTheTemplesLastStageIsWalked()
    {
        // common_D8_clear_yoru sets 0x11cc and common_D8_clear_shinya 0x11cd the same night (chapter 8, steps 2 and 3).
        var walks = Committed.Value;
        RowWalk[] rows =
        [
            new(63, 0x11cc, "call", null, false, false, 0, 0, 0, "no field event ends it (call)"),
            new(64, 0x11cd, "call", null, false, false, 0, 0, 0, "no field event ends it (call)"),
        ];

        var cleared = Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.Temple, 209, true)]);
        var stuck = Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.Temple, 209, false)]);

        Assert.All(cleared, row => Assert.True(row.Reached, row.Reason));
        Assert.All(stuck, row => Assert.Equal(TimeWalks.NotCleared, row.Reason));
    }

    [Fact]
    public void TheWaterwaysStagesEndAtMap188sDoor0006()
    {
        // 0x3c3e: map 188's post_fadein_init on the way back from map 189; door_0006 sets 0x11a8 and calls the calendar.
        var plans = Stages(Dungeon.Waterway).Plans;
        var last = plans[^1];

        Assert.Equal(Enumerable.Range(0x3c2e, 17), plans.Select(plan => plan.Flag));
        Assert.All(plans, plan => Assert.Equal(41, plan.Row));
        // Without the game's ground no arrival of map 188 stands on any, so the plan names the map and has no walk.
        Assert.Equal((0x3c3e, "interact", "map 188 has no arrival on its ground"), (last.Flag, last.Trigger, last.Problem));
    }

    [Fact]
    public void TheTemplesStagesEndAtMap209sE1()
    {
        // 0x3c51: gimmick_0157_005's s_1 on map 207; map 209's e_1 sets 0x2f0a, which common_D8_clear_yoru reads.
        var plans = Stages(Dungeon.Temple).Plans;
        var last = plans[^1];

        Assert.Equal(Enumerable.Range(0x3c4c, 6), plans.Select(plan => plan.Flag));
        Assert.All(plans, plan => Assert.Equal(63, plan.Row));
        Assert.Equal((0x3c51, "walk-in", "map 209 has no arrival on its ground"), (last.Flag, last.Trigger, last.Problem));
    }

    [Fact]
    public void RowEightyNineIsClearedOnlyOnceTheCapitalDungeonsLastStageIsWalked()
    {
        // D11_clear_yoru sets row 89's 0x1202 the night after map 574's door_0002 (chapter 10, step 13); before #2375 no
        // walked dungeon named it, so the row said it had no stage walk.
        var walks = Committed.Value;
        RowWalk[] rows = [new(89, 0x1202, "call", null, false, false, 0, 0, 0, "no field event ends it (call)")];

        var cleared = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.CapitalDungeon, 574, true)]));
        var stuck = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(Dungeon.CapitalDungeon, 574, false)]));

        Assert.True(Dungeon.CapitalDungeon.Clears(walks.Rows.Single(row => row.Row == 89)));
        Assert.True(cleared.Reached, cleared.Reason);
        Assert.Equal(TimeWalks.NotCleared, stuck.Reason);
    }

    [Fact]
    public void TheCapitalDungeonsStagesEndAtMap574sDoor0002()
    {
        // 0x3c5f: map 574's door_0003; door_0002 sets 0x3104 and calls the calendar, which D11_clear_yoru reads.
        var plans = Stages(Dungeon.CapitalDungeon).Plans;
        var last = plans[^1];

        Assert.Equal(Enumerable.Range(0x3c54, 12), plans.Select(plan => plan.Flag));
        Assert.All(plans, plan => Assert.Equal(89, plan.Row));
        Assert.Equal((0x3c5f, "interact", 574, (string?)null), (last.Flag, last.Trigger, last.Goal?.Map, last.Problem));
    }

    // story-events.json's events of chapter 10's middle stages, with the maps their blocks load (#2377, build 548ddc95):
    // map 569's door_0008, the wings (map 570's door_0004, map 572's entry), and map 569's entry once both are done.
    private static readonly StoryTriggerRecord[] Wings =
    [
        .. Events,
        new("f_0161_005", "door", "door_0008", [], [0x3131], [0x3c5b, 0x3131]),
        new("f_0161_006", "door", "door_0004", [0x313a], [0x313b], [0x313b, 0x30fd, 0x3c5d]),
        new("f_0161_008", "entry", "init", [], [0x3142], [0x3142, 0x30fe]),
        new("f_0161_008", "entry", "post_fadein_init", [], [0x314b], [0x314b, 0x3c5c], Loads: [new(569, 0)]),
        new("f_0161_005", "entry", "post_fadein_init", [0x313b, 0x3142], [0x3133], [0x3133, 0x3c5e, 0x3103, 0x11ff]),
    ];

    [Fact]
    public void Map568sEntryScriptMovesThePlayerToMap566WhoseEntrySetsTheNextFlag()
    {
        // Map 568's init sets 0x312f; its post_fadein_init sets 0x3130 and loads map 566's position 0, whose
        // post_fadein_init with 0x312f on sets 0x3c5a (chapter 10, steps 6 and 7; story-events.json, build 548ddc95).
        // Before #2377 the walk stayed on map 568 and went back through its door to map 567.
        var walks = Committed.Value;
        StoryTriggerRecord[] events =
        [
            new("f_0161_004", "entry", "init", [], [0x312f], [0x312f, 0x30fc]),
            new("f_0161_004", "entry", "post_fadein_init", [], [0x3130], [0x3130], Loads: [new(566, 0)]),
            new("f_0161_002", "entry", "post_fadein_init", [0x312f], [0x310b], [0x310b, 0x3c5a, 0x3102, 0x11fe]),
        ];
        var graph = new StoryFlagGraph(walks.Rows, events, [], walks.World.FieldOf, walks.World.FunctionOf);

        var game = new FakeFieldGame(walks.World, graph, walks.World.Arrivals(568)[0]);
        var back = new FakeFieldGame(walks.World,
            new StoryFlagGraph(walks.Rows, events, [0x3130], walks.World.FieldOf, walks.World.FunctionOf), walks.World.Arrivals(568)[0]);

        Assert.Equal(566, game.Map.Id);
        Assert.Equal((walks.World.Arrivals(566)[0].X, walks.World.Arrivals(566)[0].Z), (game.X, game.Z));
        Assert.True(game.Has(0x3c5a));
        Assert.Equal(568, back.Map.Id);
    }

    [Fact]
    public void TheCapitalDungeonsEastWingComesFirstAndTheWestWingsMoveEndsTheStageAfter()
    {
        // Neither wing's event needs the other's flags, and map 569's 0x3c5e needs both: the east wing (map 570, one
        // crossing from map 569) comes before the west (map 572, two), as the guidance leads. Map 572's entry then moves
        // the player to map 569, whose entry sets 0x3c5e at once: 0x3c5c's stage has nothing to walk.
        var plans = Stages(Dungeon.CapitalDungeon, Wings).Plans;

        Assert.Equal([0x3c5b, 0x3c5d, 0x3c5c, 0x3c5e], plans.Select(plan => plan.Flag).Where(flag => flag is >= 0x3c5b and <= 0x3c5e));
        var east = plans.Single(plan => plan.Flag == 0x3c5b);
        var west = plans.Single(plan => plan.Flag == 0x3c5d);
        var back = plans.Single(plan => plan.Flag == 0x3c5c);
        Assert.Equal((0x3c5d, 570), (east.Goal?.Flag, east.Goal?.Map));
        Assert.Equal((0x3c5c, 572), (west.Goal?.Flag, west.Goal?.Map));
        Assert.True(back.OnArrival);
        Assert.Equal("the script that sets it loads map 569, whose entry ends it", back.Problem);
        Assert.Equal(0x3c5f, plans[^1].Flag);
    }

    [Fact]
    public void OfTwoIndependentStagesTheFartherOneKeepsItsPlaceInFlagOrder()
    {
        // Made-up setters: 0x3c5c on map 570 (one crossing from map 569), 0x3c5d on map 572 (two): no swap.
        StoryTriggerRecord[] events =
        [
            .. Events,
            new("f_0161_005", "door", "door_0008", [], [0x3131], [0x3c5b, 0x3131]),
            new("f_0161_006", "entry", "post_fadein_init", [], [], [0x3c5c]),
            new("f_0161_008", "entry", "post_fadein_init", [], [], [0x3c5d]),
        ];

        var plans = Stages(Dungeon.CapitalDungeon, events).Plans;

        Assert.Equal([0x3c5b, 0x3c5c, 0x3c5d], plans.Select(plan => plan.Flag).Where(flag => flag is >= 0x3c5b and <= 0x3c5d));
    }

    private static StageWalk Last(Dungeon dungeon, int map, bool reached) =>
        new(dungeon.LastFlag, dungeon.Row(dungeon.LastFlag), "walk-in", map, map, map, reached, 1, 1, "");

    private static StageWalks Stages(Dungeon dungeon, IReadOnlyList<StoryTriggerRecord>? events = null)
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(Path.Combine(data, "fields", "maps"), (_, _) => null, (_, _) => null);
        return new(new RealWalks(data, world, archive: null, events ?? Events), dungeon);
    }

    // No ground without the game's archive: every bed is taken as reachable, as in TimeWalksTests.
    private static TimeWalks Time(RealWalks walks)
    {
        var data = RealMapsTests.DataFolder();
        return new(
            GameSchedule.Load(Path.Combine(data, "calendar", "schedule.json")), TravelPath.Load(Path.Combine(data, "travel")),
            RestSpot.Of(walks.World), walks.Rows, _ => true, walks.World.FieldOf);
    }
}
