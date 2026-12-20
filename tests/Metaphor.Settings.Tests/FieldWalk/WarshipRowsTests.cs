namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The walk over chapters 6 and 7 (#1871; #2232, #2233), rows 42 to 61, over the committed data (game build
/// 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class WarshipRowsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    // story-events.json's events that set the warship's first, second and last dungeon flags and 0x2e08, made by
    // docs/findings/story-events-from-scripts-static.md steps 1 and 2 (game build 548ddc95).
    private static readonly StoryTriggerRecord[] Events =
    [
        new("f_0156_001", "collision", "e_2", [], [0x2e10], [0x2e10, 0x3c3f]),
        new("f_0156_001", "entry", "init", [], [0x2e01], [0x3c3f]),
        new("f_0156_001", "entry", "init", [0x2e01], [], [0x3c40, 0x2e0f, 0x2e10]),
        new("f_0156_015", "collision", "e_1", [], [0x2e01], [0x2e01, 0x11b3, 0x3c40]),
        new("f_0156_010", "prompt", "e_1", [0x2e25], [], [0x2e61, 0x2e26, 0x2e27, 0x2e60, 0x2903, 0x2e06, 0x2e07, 0x3c48]),
        new("f_0156_009", "door", "door10", [0x2e06], [0x2e08], [0x2e08, 0x2905], Calendar: true),
    ];

    [Fact]
    public void BrilhavensFreeNightsPassAtTheSpidersDenBedUntilTheThirteenthsMorning()
    {
        var walks = Committed.Value;
        var time = Time(walks);
        // Row 50 starts at 0x11b5, which common_D7_clear_yoru sets from 07-23 yoru, when the calendar places the player on
        // map 10 (f_0003_003); day_13_asa sets 0x11b6 (docs/findings/chapter7-story-steps-static.md).
        var row = walks.Rows.Single(any => any.Row == 50);

        var plan = time.Plan(row);

        Assert.True(plan.Reached, plan.Problem);
        Assert.Contains("rest at map 34 collision_001", plan.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowAFieldEventStartedInTheSlotBeforeStartsWhereTheWalkBeforeLeftThePlayer()
    {
        var walks = Committed.Value;
        // Map 219's post_fadein_init sets 0x11b8 in the 08-13 yoru slot, which placed the player on map 219; row 52's door
        // KING01_CHURCH01 on map 1 sets 0x11b9 and places map 114 position 1, calling no calendar. day_14_hiru sets 0x11ba
        // (docs/findings/chapter7-story-steps-static.md, steps 3 to 5).
        RowWalk[] rows =
        [
            new(52, 0x11b9, "interact", 1, true, true, 62_300, 1, 0, "", EndMap: 114),
            new(53, 0x11ba, "calendar", null, false, false, 0, 0, 0, "no field event ends it (calendar)"),
        ];
        var failed = rows[0] with { Reached = false, Reason = "the time budget ran out" };

        var row = Sweep.Simulate(rows, walks, Time(walks), [])[1];
        var stuck = Sweep.Simulate([failed, rows[1]], walks, Time(walks), [])[1];

        Assert.True(row.Reached, row.Reason);
        Assert.Contains("rest at map 114", row.Reason, StringComparison.Ordinal);
        Assert.False(stuck.Reached);
        Assert.Contains("(map 219)", stuck.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void RowFortyEightsNightPassesAtTheSpidersDenBedAndTheDawnSlotEndsIt()
    {
        var walks = Committed.Value;
        // Row 47's club sets 0x11b3 on 07-22 yoru, which places the player on map 34 position 0; day_23_yoake sets 0x11b4
        // (docs/findings/chapter6-story-steps-static.md, step 7).
        var row = walks.Rows.Single(any => any.Row == 48);

        var plan = Time(walks).Plan(row);

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal("rest at map 34 collision_001", plan.Summary);
        Assert.Equal(34, plan.EndMap);
    }

    [GameArchiveFact]
    public void RowFiftyFiveIsWalkedAsATalkToFollowerNineOnMap9AndReached()
    {
        var game = GameArchive.Find(Environment.GetEnvironmentVariable)!;
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(
            Path.Combine(data, "fields", "maps"), (a, b) => game.Nav(a, b), (a, b) => game.Mesh(a, b));
        var walks = new RealWalks(data, world, game.Open, []);

        var plan = walks.Plan(walks.Rows.Single(any => any.Row == 55));

        // 09_Neueirus_normal.cnut's NormalTalk sets 0x11bd; the follower stands on f_0003_002 (map 9) from 0x11bb until
        // 0x11bd (data/people/placements.json).
        Assert.True(plan.Goal is not null, plan.Problem);
        Assert.Equal(("talk", "f_0003_002"), (plan.Setter!.Trigger, plan.Setter.Field));
        Assert.Equal(["npc_neueirus"], plan.Setter.Names);
        Assert.Equal((9, true), (plan.Goal.Map, plan.Goal.Confirm));
        using var field = VirtualField.Start(walks.Fixture(plan), Sweep.Settings);
        var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

        new FollowTheModPlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
    }

    [Fact]
    public void TheWarshipsFirstStageEndsAtMap225sE1AndNotAtMap211sEntryOnAReturn()
    {
        // Map 211's entry sets 0x3c40 only with 0x2e01 on, which map 225's e_1 sets: the first time, e_1 ends the stage.
        // Without the game's ground no arrival of map 225 stands on any, so the plan names the map and has no walk.
        var plan = Stages().Plans[0];

        Assert.Equal((0x3c3f, "walk-in"), (plan.Flag, plan.Trigger));
        Assert.Equal("map 225 has no arrival on its ground", plan.Problem);
    }

    [Fact]
    public void AStageNoFieldEventEndsStillSetsItsFlagForTheStagesAfter()
    {
        // 0x3c41 to 0x3c47 are set by a talk scene, a fight and the maps' own scripts; the last stage starts with them.
        var plans = Stages().Plans;
        var last = plans[^1];

        Assert.Equal(Enumerable.Range(0x3c3f, 10), plans.Select(plan => plan.Flag));
        // #2397: the reason names what sets the next flag, a shared helper no map's thing runs.
        Assert.Equal("no map's thing or entry runs what sets 0x3c42: DNG_G_D7_2_EN_END", plans.Single(plan => plan.Flag == 0x3c41).Problem);
        Assert.Equal((0x3c48, 49), (last.Flag, last.Row));
        Assert.Equal((219, true), (last.Goal!.Map, last.Goal.Confirm));
        Assert.All(Enumerable.Range(0x3c41, 8), flag => Assert.Contains(flag, last.Flags));
        Assert.Contains(0x2e06, last.Flags);
        Assert.DoesNotContain(0x2e08, last.Flags);
    }

    [Fact]
    public void RowFortyNineIsClearedOnlyOnceTheWarshipsLastStageIsWalked()
    {
        var walks = Committed.Value;
        RowWalk[] rows = [new(49, 0x11b5, "call/entry", null, false, false, 0, 0, 0, "no field event ends it (call)")];
        StageWalk Last(bool reached) => new(Dungeon.Warship.LastFlag, 49, "interact", 219, 219, 219, reached, 1, 1, "");

        var cleared = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(true)]));
        var stuck = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), [Last(false)]));
        var chapterOne = Assert.Single(Sweep.Simulate(rows, walks, Time(walks),
            [new(StageWalks.LastFlag, 17, "walk-in", 176, 176, 176, true, 1, 1, "")]));

        Assert.True(cleared.Reached, cleared.Reason);
        Assert.Equal("dungeon clear", cleared.Reason);
        Assert.False(stuck.Reached);
        Assert.Equal(TimeWalks.NotCleared, stuck.Reason);
        Assert.False(chapterOne.Reached);
    }

    [Fact]
    public void BackOnMap215WithTheKeyTheEntryScriptSetsThePartyOnTheUpperDeck()
    {
        // fini_0156_005's post_fadein_init, with 0x2e04 on and 0x2e1a off, sets the party at (11330, -191, -290)
        // (docs/findings/ladders-join-the-warship-decks-static.md). door3's arrival, 3, is on the lower deck.
        var walks = Committed.Value;
        var map = walks.World.MapsOf("f_0156_005").Single();
        var door3 = new Arrival(map, 2782.6f, -574, -1117.4f);
        FakeFieldGame Game(params int[] flags) => new(
            walks.World, new StoryFlagGraph(walks.Rows, [], flags, walks.World.FieldOf, walks.World.FunctionOf), door3);

        var withKey = Game(0x2e04);
        var before = Game();
        var again = Game(0x2e04, 0x2e1a);

        Assert.Equal((11330f, -290f), (withKey.X, withKey.Z));
        Assert.Equal((2782.6f, -1117.4f), (before.X, before.Z));
        Assert.Equal((2782.6f, -1117.4f), (again.X, again.Z));
    }

    [Fact]
    public void AnEntryBlockWhoseFlagsWaitIsNotTakenAsPlayedWithTheBlockThatEndedTheStage()
    {
        // fini_0156_005's post_fadein_init: one block sets 0x3c44 on the first arrival, another sets 0x2e1a only once map
        // 216's entry has set 0x2e04 (story-events.json, build 548ddc95). Taking both as played kept the party on the
        // lower deck in 0x3c47's walk.
        StoryTriggerRecord[] events =
        [
            .. Events,
            new("f_0156_005", "entry", "post_fadein_init", [], [0x2e19], [0x2e19, 0x3c44, 0x2906]),
            new("f_0156_005", "entry", "post_fadein_init", [0x2e04], [0x2e1a], [0x2e1a]),
        ];

        var flags = Stages(events).Plans.Single(plan => plan.Flag == 0x3c47).Flags;

        Assert.Contains(0x2e19, flags);
        Assert.DoesNotContain(0x2e1a, flags);
    }

    private static StageWalks Stages(IReadOnlyList<StoryTriggerRecord>? events = null)
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(Path.Combine(data, "fields", "maps"), (_, _) => null, (_, _) => null);
        return new(new RealWalks(data, world, archive: null, events ?? Events)
        {
            Unplaced = new Dictionary<int, IReadOnlyList<string>> { [0x3c42] = ["DNG_G_D7_2_EN_END"] },
        }, Dungeon.Warship);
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
