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

    private static StageWalk Last(Dungeon dungeon, int map, bool reached) =>
        new(dungeon.LastFlag, dungeon.Row(dungeon.LastFlag), "walk-in", map, map, map, reached, 1, 1, "");

    private static StageWalks Stages(Dungeon dungeon)
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(Path.Combine(data, "fields", "maps"), (_, _) => null, (_, _) => null);
        return new(new RealWalks(data, world, archive: null, Events), dungeon);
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
