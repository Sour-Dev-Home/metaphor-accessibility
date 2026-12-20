using System.Text.Json;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The walk past chapter 1 (#1871; chapters 3 to 5, #2229 to #2231): rows whose story call is a talk to a placed
/// person, rows one event ends together with the row before, and the per-chapter counts, over the committed data (game
/// build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class LaterChapterRowsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    [Fact]
    public void BardonsCallIsATalkToTheFollowerTheLayoutPlacesOnMap152()
    {
        var walks = Committed.Value;
        var talks = Talks(walks);

        var row = talks.With(walks.Rows.Single(row => row.Row == 29));

        // The follower layout gives npc_bardon_01 on f_0002_004 the script 13_Bardon.cnut and function f13_e07_011_001,
        // placed from 0x1194 until 0x1195 (data/people/placements.json).
        var talk = Assert.Single(row.Setters, setter => setter.Trigger == "talk");
        Assert.Equal("f_0002_004", talk.Field);
        Assert.Equal(["npc_bardon_01"], talk.Names);
        Assert.Equal(TriggerKind.Interact, talk.Walk);
    }

    [Fact]
    public void ACallWithNoScriptIsATalkToThePersonItsCallersScriptPlacesWhileTheRowIsCurrent()
    {
        var walks = Committed.Value;

        var row = Talks(walks).With(walks.Rows.Single(row => row.Row == 30));

        // npc_0002_001_CLIFF_04's script stands at npc_0002_001_CLIFF_25_01 from 0x1195 until 0x1199, and at
        // npc_0002_001_CLIFF_21_01 only from 0x1199, after row 30.
        var talk = Assert.Single(row.Setters, setter => setter.Trigger == "talk");
        Assert.Equal("f_0002_001", talk.Field);
        Assert.Equal(["npc_0002_001_CLIFF_25_01"], talk.Names);
    }

    // #2347: row 84's talk is npc_0006_006_FOREST_001_01's talk01, and row-setters.json names both people that script
    // stands at. Only npc_0006_006_FOREST_06_01 runs talk01, from 0x11f8 until 0x11f9; npc_0006_006_FOREST_01 runs
    // talk02, from 0x11f9 (data/people/placements.json).
    [Fact]
    public void ATalkNamingSeveralPeopleIsToTheOneWhoRunsItsFunctionWhileTheRowIsCurrent()
    {
        var walks = Committed.Value;

        var row = Talks(walks).With(walks.Rows.Single(row => row.Row == 84));

        var talk = Assert.Single(row.Setters, setter => setter.Trigger == "talk");
        Assert.Equal(["npc_0006_006_FOREST_06_01"], talk.Names);
    }

    [Fact]
    public void ARowWithNoCallAPersonsScriptHoldsIsLeftAsItIs()
    {
        var walks = Committed.Value;
        var row = walks.Rows.Single(row => row.Row == 34);

        Assert.Same(row, Talks(walks).With(row));
    }

    [Fact]
    public void RowThirtysDraftOnTheSquareStandsAtThePersonWhoseScriptCallsTheScene()
    {
        // waypoints.json's row 30 draft on f_0002_001 is the person to talk to; the people table gives
        // npc_0002_001_CLIFF_04's script to npc_0002_001_CLIFF_25_01 while row 30 is current (data/people/placements.json).
        var data = RealMapsTests.DataFolder();
        using var waypoints = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "objectives", "waypoints.json")));
        var draft = waypoints.RootElement.GetProperty("waypoints").EnumerateArray()
            .Single(point => point.GetProperty("field").GetString() == "f_0002_001" && point.GetProperty("row").GetInt32() == 30);
        var spot = PeopleTalks.Spots(File.ReadAllText(Path.Combine(data, "people", "placements.json")))
            .Single(spot => spot is { Field: "f_0002_001", Name: "npc_0002_001_CLIFF_25_01" });

        Assert.Equal("npc_0002_001_CLIFF_04", spot.Script);
        Assert.InRange(MathF.Sqrt(MathF.Pow(draft.GetProperty("x").GetSingle() - spot.X, 2) +
            MathF.Pow(draft.GetProperty("z").GetSingle() - spot.Z, 2)), 0, FakeFieldGame.TalkReach);
    }

    [Fact]
    public void ARowOneEventEndsWithTheRowBeforeTakesThatRowsWalk()
    {
        var walks = Committed.Value;
        var e2 = new RowSetter("f_0155_002:e_2", "walk-in", "f_0155_002", "volume", "e_2", ["e_2"], [], [0x2d01]);
        RowPlan Plan(int row, RowSetter setter) => new(walks.Rows.Single(any => any.Row == row), setter, null, null, null);
        var walked = new RowWalk(38, 0x11a3, "walk-in", 184, true, true, 43_600, 1, 0, "", EndMap: 29);
        var failed = walked with { Reached = false, Reason = "the time budget ran out" };

        var together = Sweep.SetTogether(Plan(38, e2), Plan(39, e2), walked);
        var stuck = Sweep.SetTogether(Plan(38, e2), Plan(39, e2), failed);
        var apart = Sweep.SetTogether(Plan(38, e2), Plan(39, e2 with { Id = "f_0155_002:e_4" }), walked);

        Assert.NotNull(together);
        Assert.Equal((39, 0x11a4, true, 38, 29), (together.Row, together.Flag, together.Reached, together.With, together.EndMap));
        Assert.Equal("row 38's walk: one event sets both flags", together.Reason);
        Assert.False(stuck!.Reached);
        Assert.Equal("the time budget ran out", stuck.Reason);
        Assert.Null(apart);
    }

    [Fact]
    public void ARowStartingInTheSlotOfTheEventBeforeStartsWhereThatEventSentThePlayer()
    {
        var walks = Committed.Value;
        var time = Time(walks);
        // Row 40 starts at 0x11a4, which map 184's e_2 sets on 07-04 yoru after day_04_yoru placed the player on the road
        // (map 7), and sends them to the tavern (map 29); day_05_yoake sets 0x11a5.
        var row = walks.Rows.Single(any => any.Row == 40);

        var fromTheEvent = time.Plan(row, from: 29, fromAt: time.SetBy(0x11a2));
        var fromTheSlot = time.Plan(row, from: 29);

        Assert.Equal(GameTime.Parse("07-04 yoru"), time.SetBy(0x11a2));
        Assert.True(fromTheEvent.Reached, fromTheEvent.Problem);
        Assert.Contains("rest at map 452", fromTheEvent.Summary, StringComparison.Ordinal);
        Assert.False(fromTheSlot.Reached);
        Assert.Contains("(map 7)", fromTheSlot.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSweepCarriesTheMapAndSlotOfARowsEventToTheSimulatedRowAfterIt()
    {
        var walks = Committed.Value;
        RowWalk[] rows =
        [
            new(38, 0x11a3, "walk-in", 184, true, true, 43_600, 1, 0, "", EndMap: 29),
            new(39, 0x11a4, "walk-in", 184, true, true, 43_600, 1, 0, "row 38's walk: one event sets both flags", EndMap: 29, With: 38),
            new(40, 0x11a5, "calendar", null, false, false, 0, 0, 0, "no field event ends it (calendar)"),
        ];

        var row = Sweep.Simulate(rows, walks, Time(walks), [])[2];
        // Had e_2 called the calendar with the flags it sets (story-events.json's calendar mark, on no branch), time would
        // have moved on from its slot, and row 40, whose start e_2 sets, starts by that call (#2326).
        var calling = new RealWalks(
            RealMapsTests.DataFolder(), walks.World, archive: null,
            [new("f_0155_002", "collision", "e_2", [], [0x2d01], [0x2d01, 0x11a3, 0x11a4], Calendar: true)]);
        var moved = Sweep.Simulate(rows, calling, Time(walks), [])[2];

        Assert.True(row.Simulated);
        Assert.True(row.Reached, row.Reason);
        Assert.True(moved.Reached, moved.Reason);
        Assert.Contains("the calendar call of the event that started it", moved.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("(map 7)", moved.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowAnotherDungeonsClearEndsSaysItsStagesArentWalked()
    {
        var walks = Committed.Value;
        RowWalk[] rows = [new(41, 0x11a9, "call/gem", null, false, false, 0, 0, 0, "no field event ends it (call)")];

        var row = Assert.Single(Sweep.Simulate(rows, walks, Time(walks), []));

        Assert.False(row.Reached);
        Assert.Equal(Sweep.NoStages, row.Reason);
    }

    [Fact]
    public void TheTableCountsEachChapterAndKeepsRowsOneToTwentyEight()
    {
        RowWalk[] rows =
        [
            new(2, 0x116a, "walk-in", 3, true, true, 13_600, 2, 0, ""),
            new(29, 0x1195, "talk", 152, true, true, 20_800, 2, 0, ""),
            new(31, 0x1197, "calendar", null, false, true, 0, 0, 0, "pass time", Simulated: true),
            new(34, 0x119b, "call/menu", null, false, false, 0, 0, 0, "no field event ends it (call, menu)"),
        ];
        var chapters = ChapterRows.Of(File.ReadAllText(Path.Combine(RealMapsTests.DataFolder(), "objectives", "chapters.json")));

        var table = CoverageTable.Of(rows, [], "548ddc95", "follow-the-mod", chapters: chapters);

        Assert.Equal(new ChapterRows(5, 41, 41), chapters[4]);
        Assert.Contains("Rows 1 to 28: 1 reached by a walk, 0 in simulation, 0 not reached.", table, StringComparison.Ordinal);
        Assert.Contains("- Chapter 1, rows 1 to 8: 1 reached by a walk, 0 in simulation, 0 not reached.", table, StringComparison.Ordinal);
        Assert.Contains("- Chapter 3, rows 19 to 32: 1 reached by a walk, 1 in simulation, 0 not reached.", table, StringComparison.Ordinal);
        Assert.Contains("- Chapter 4, rows 33 to 40: 0 reached by a walk, 0 in simulation, 1 not reached.", table, StringComparison.Ordinal);
        Assert.DoesNotContain("- Chapter 2,", table, StringComparison.Ordinal);
    }

    [Fact]
    public void RowSeventyThreesSharedInitIsEnteringAFieldWhoseEntryScriptHoldsIt()
    {
        // #2349: row-setters.json names row 73's setter *:init with no field; the story events say which fields' entry
        // scripts hold it (two of the seven, docs/findings/chapter8-story-steps-static.md).
        var file = Path.Combine(Path.GetTempPath(), $"story-events-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """
            {"events": [
              {"id": "*:init", "trigger": "entry", "field": null, "object": null, "key": null, "needs": ["0x11dc"], "needsOff": ["0x11dd"], "sets": ["0x11dd"], "calendar": false, "calendarAlways": false, "branches": [], "entryFields": ["f_0005_001", "f_0015_003"]},
              {"id": "*:post_fadein_init#1:+0x1901", "trigger": "call", "field": null, "object": null, "key": null, "needs": [], "needsOff": ["0x1901"], "sets": ["0x1901"], "calendar": false, "calendarAlways": false, "branches": [], "entryFields": ["f_0001_002"]},
              {"id": "*:Car_AccessSpot_Col_Ctrl", "trigger": "entry", "field": null, "object": null, "key": null, "needs": [], "needsOff": [], "sets": ["0x1ad6"], "calendar": false, "calendarAlways": false, "branches": [], "entryFields": []}
            ]}
            """);
        try
        {
            var events = StoryData.Events(file);
            var walks = new RealWalks(RealMapsTests.DataFolder(), Committed.Value.World, archive: null, events);
            var row = walks.Rows.Single(row => row.Row == 73);
            var graph = new StoryFlagGraph(walks.Rows, [], row, row.Setters[0], walks.World.FieldOf, walks.World.FunctionOf);
            var map14 = walks.World.MapsOf("f_0005_001").Single();

            // A shared fade-in call runs on arrival as one field's does: an entry record per field.
            Assert.Equal(["f_0005_001", "f_0015_003", "f_0001_002"], events.Select(record => record.Field));
            Assert.Equal(["init", "init", "post_fadein_init"], events.Select(record => record.Function));
            Assert.All(events, record => Assert.Equal("entry", record.Kind));
            Assert.Equal(["f_0005_001", "f_0015_003"], row.Setters.Select(setter => setter.Field));
            Assert.All(row.Setters, setter => Assert.Equal(TriggerKind.Entry, setter.Walk));
            Assert.Contains(new FlagChange(0x11dd, true),
                graph.Effects(map14, FakeFieldGame.EntryThing, TriggerKind.Entry, flag => flag == 0x11dc));
            Assert.DoesNotContain(new FlagChange(0x11dd, true),
                graph.Effects(map14, FakeFieldGame.EntryThing, TriggerKind.Entry, flag => flag is 0x11dc or 0x11dd));
            // Without the events the setter has no field, so no walk.
            Assert.Null(Assert.Single(Committed.Value.Rows.Single(row => row.Row == 73).Setters).Walk);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void RowSeventyFiveSaysItsFieldHasNoArrivalPointsNotThatTheyAreOffTheGround()
    {
        // #2349: map 238's field has no .pos in the archive (build 548ddc95), so the world model holds no arrival there.
        var walks = Committed.Value;

        var plan = walks.Plan(walks.Rows.Single(row => row.Row == 75));

        Assert.Null(plan.Goal);
        Assert.Equal("f_0159_001 has no arrival points in its file", plan.Problem);
    }

    // No ground without the game's archive: every bed is taken as reachable, as in TimeWalksTests.
    private static TimeWalks Time(RealWalks walks)
    {
        var data = RealMapsTests.DataFolder();
        return new(
            GameSchedule.Load(Path.Combine(data, "calendar", "schedule.json")), TravelPath.Load(Path.Combine(data, "travel")),
            RestSpot.Of(walks.World), walks.Rows, _ => true, walks.World.FieldOf);
    }

    private static PeopleTalks Talks(RealWalks walks) => new(
        PeopleTalks.Spots(File.ReadAllText(Path.Combine(RealMapsTests.DataFolder(), "people", "placements.json"))),
        walks.Rows.Min(row => row.Starts), walks.Rows.Max(row => row.EndedBy));
}
