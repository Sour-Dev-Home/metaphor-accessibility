namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Rows time ends, simulated (#1871): the scheduler's slots from <c>data/calendar/schedule.json</c>, the travel
/// map's paths from <c>data/travel/</c> and the beds and camps of <c>data/fields/maps</c> (game build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class TimeWalksTests
{
    private static readonly Lazy<(RealWalks Walks, TimeWalks Time)> Committed = new(() =>
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(Path.Combine(data, "fields", "maps"), (_, _) => null);
        var walks = new RealWalks(data, world, archive: null, []);
        // No ground without the game's archive: every bed is taken as reachable here; the sweep checks it on the ground.
        return (walks, new TimeWalks(
            GameSchedule.Load(Path.Combine(data, "calendar", "schedule.json")), TravelPath.Load(Path.Combine(data, "travel")),
            RestSpot.Of(world), walks.Rows, _ => true, world.FieldOf));
    });

    private const int Starts = 0x100;
    private const int Ends = 0x101;

    [Fact]
    public void TheCalendarReadsASlotAndStepsThroughTheDayIntoTheNext()
    {
        var evening = GameTime.Parse("06-03 yoru");

        Assert.Equal(new GameTime(6, 3, 5), evening);
        Assert.Equal("06-03 shinya", evening.Next().ToString());
        Assert.Equal(new GameTime(6, 4, 0), evening.Next().Next());
        Assert.Equal(new GameTime(7, 1, 0), new GameTime(6, 30, 6).Next());
        Assert.True(evening.Night);
        Assert.False(GameTime.Parse("06-03 hiru").Night);
        Assert.True(GameTime.Parse("06-03 asa") < evening);
    }

    [Fact]
    public void EveryChapterOneRowTimeEndsIsReachedInSimulationOverTheCommittedData()
    {
        var (walks, time) = Committed.Value;

        // In story order: each row starts where the one before left the player (a walked row: unknown here).
        var plans = new Dictionary<int, TimePlan>();
        int? left = null;
        foreach (var row in walks.Rows.Where(row => row.Row <= 28).Select(walks.CalendarCalls))
        {
            if (!TimeWalks.Applies(row))
            {
                left = null;
                continue;
            }
            // Row 21 starts by an event that calls the calendar (the sweep reads it from story-events.json, which this
            // world has none of).
            var plan = time.Plan(row, row.Row == 3 ? (26, true) : null, cleared: true, from: left,
                started: row.Row == 21 ? true : null);
            plans[row.Row] = plan;
            left = plan.EndMap;
        }

        Assert.Equal([3, 4, 5, 6, 7, 8, 10, 14, 15, 18, 19, 21, 22, 24, 25, 27, 28], plans.Keys.Order());
        Assert.All(plans.Values, plan => Assert.True(plan.Reached, $"row {plan.Row.Row}: {plan.Problem}"));
        // Row 4's trip goes from the capital to the fort (f_0150_002, map 138, where day_05_yoru places the player);
        // row 5 rests at the fort's camp fire (map 374), row 7 at the mine's rest area (map 147).
        Assert.Contains("travel f_0001_001 to f_0150_002", plans[4].Summary, StringComparison.Ordinal);
        Assert.Contains("rest at map 374 collision_000", plans[5].Summary, StringComparison.Ordinal);
        Assert.Contains("rest at map 147 collision_002", plans[7].Summary, StringComparison.Ordinal);
        Assert.Contains("travel f_0151_001 to f_0001_001", plans[8].Summary, StringComparison.Ordinal);
        Assert.Equal([TimeAction.DungeonClear], plans[18].Steps.Select(step => step.Action));
        Assert.Equal(TimeAction.CalendarCall, plans[3].Steps[0].Action);
        // Row 10's night passes at the inn's bed, row 21's by row 20's Col_e05_002_001m; row 22 starts at
        // day_23_asa, which loads no field, so the scheduler goes on to day_23_hiru by itself; row 14's one step by day
        // goes from day_11_hiru past the empty yugata to day_11_yoru. Row 28's night passes at Martira's inn (map 452).
        Assert.Equal([TimeAction.Rest], plans[10].Steps.Select(step => step.Action));
        Assert.Equal([TimeAction.CalendarCall], plans[21].Steps.Select(step => step.Action));
        Assert.Equal([TimeAction.PlaysOn], plans[22].Steps.Select(step => step.Action));
        Assert.Equal([TimeAction.PassTime], plans[14].Steps.Select(step => step.Action));
        Assert.Contains("rest at map 452 collision_bed", plans[28].Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TheForestsMirrorBedIsNoRestSpotAndTheInnsBedIs()
    {
        var spots = RestSpot.Of(Committed.Value.Walks.World);

        Assert.DoesNotContain(spots, spot => spot.Field == "f_0006_005");
        Assert.Contains(spots, spot => spot is { Field: "f_0011_001", Function: "Col_Bed" });
    }

    [Fact]
    public void ANightPassesAtABedThePlayerCanReachAndTheMorningsSlotEndsTheRow()
    {
        var time = Time([Slot("06-02 yoru", on: [Starts], places: 5), Slot("06-03 asa", on: [Ends])], reachable: true);

        var plan = time.Plan(Row("06-03 asa"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.Rest], plan.Steps.Select(step => step.Action));
        Assert.Equal(GameTime.Parse("06-03 asa"), plan.Steps[0].To);
    }

    [Fact]
    public void ANightsRestPlaysOnPastAMorningThatLoadsNoFieldToTheDayThatDoes()
    {
        // As day_13_yoru, day_14_asa and day_14_hiru: the morning plays a scene, D4_hiru loads the town.
        var time = Time(
            [Slot("06-13 yoru", on: [Starts], places: 5), Slot("06-14 asa", calls: ["common_asa"]), Slot("06-14 hiru", on: [Ends], places: 7)],
            reachable: true);

        var plan = time.Plan(Row("06-14 hiru"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.Rest], plan.Steps.Select(step => step.Action));
    }

    [Fact]
    public void WithNoBedInReachTheNightDoesNotPass()
    {
        var plan = Time([Slot("06-02 yoru", on: [Starts], places: 5), Slot("06-03 asa", on: [Ends])], reachable: false)
            .Plan(Row("06-03 asa"));

        Assert.False(plan.Reached);
        Assert.Contains("no bed or camp", plan.Problem, StringComparison.Ordinal);
        Assert.DoesNotContain("no schedule script", plan.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMountainTownsNightPassesOnTheRunner()
    {
        // #2349: after row 73 the player stands on map 14 (f_0005_001), whose place has no bed of its own the walk may use.
        var time = new TimeWalks(
            new GameSchedule([Slot("09-11 yoru", on: [Starts], places: 14), Slot("09-12 asa", on: [Ends])]), [],
            [new RestSpot(114, "f_0030_001", new PlacedThing("collision_025", ThingKind.Trigger, 0, 0, 0, Prompt: true), "Col_Rest")],
            [Row("06-02 asa")], _ => true, map => map switch { 14 => "f_0005_001", 114 => "f_0030_001", _ => null });

        var plan = time.Plan(Row("09-12 asa"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal("map 114 collision_025", Assert.Single(plan.Steps).Note);
    }

    [Fact]
    public void WithNoBedInReachAndAnEndNoLoadedScriptHoldsTheNightSaysSo()
    {
        var plan = Time([Slot("06-02 yoru", on: [Starts], places: 5)], reachable: false).Plan(Row("06-05 asa"));

        Assert.False(plan.Reached);
        Assert.Contains("its end, 06-05 asa, is in no schedule script the walk loads", plan.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLaterYearsSchedulerScriptsLoadAsLaterMonths()
    {
        // schedule_02_12 (year 2's month 12) holds 35 days, then schedule_03_01 (data/calendar/schedule.json).
        var schedule = GameSchedule.Load(Path.Combine(RealMapsTests.DataFolder(), "calendar", "schedule.json"));
        var ending = new GameTime(24, 35, 1);
        StoryRow Ended(int number) => Committed.Value.Walks.Rows.Single(row => row.Row == number);

        Assert.Contains(0x1208, schedule.At(ending)!.On);
        Assert.Contains(0x1209, schedule.At(new GameTime(25, 1, 0))!.On);
        Assert.Equal(new GameTime(24, 31, 0), schedule.Next(new GameTime(24, 30, 6)));
        Assert.Equal(new GameTime(25, 1, 0), schedule.Next(new GameTime(24, 35, 6)));
        Assert.Equal(new GameTime(12, 1, 0), schedule.Next(new GameTime(11, 30, 6)));
        Assert.Equal(ending, GameTime.Of(Ended(93).Setters.Single()));
        Assert.Equal("year 2 12-35 asa", ending.ToString());
    }

    [Fact]
    public void RowNinetyFourStartsOnTheEndingsMorning()
    {
        var (walks, time) = Committed.Value;

        var plan = time.Plan(walks.Rows.Single(row => row.Row == 94));

        // 0x1208 is set on year 2's 12-35 asa and 0x1209 on year 3's 01-01 yoake: a day's step from map 2 ends it.
        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.PlaysOn, TimeAction.PassTime], plan.Steps.Select(step => step.Action));
    }

    [Fact]
    public void ByDayOneActivityPlaysOnUntilASlotLoadsAField()
    {
        // day_11_hiru to day_11_yoru: the empty yugata loads nothing, so one call reaches the evening.
        var slots = new[] { Slot("06-11 hiru", on: [Starts], places: 5), Slot("06-11 yoru", on: [Ends], places: 5) };

        var plan = Time(slots, reachable: true).Plan(Row("06-11 yoru"));
        var stopped = Time([Slot("06-11 hiru", on: [Starts], places: 5), Slot("06-11 yugata", places: 5), Slot("06-11 yoru", on: [Ends])], reachable: true)
            .Plan(Row("06-11 yoru"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.PassTime], plan.Steps.Select(step => step.Action));
        Assert.Equal([TimeAction.PassTime, TimeAction.PassTime], stopped.Steps.Select(step => step.Action));
    }

    [Fact]
    public void ASlotThatLoadsNoFieldPlaysOnWithNoStepOfThePlayers()
    {
        // Row 22: day_23_asa sets the start flag and plays two scenes, day_23_hiru loads map 26 and sets the end flag.
        var plan = Time([Slot("06-23 asa", on: [Starts]), Slot("06-23 hiru", on: [Ends], places: 7)], reachable: true)
            .Plan(Row("06-23 hiru"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.PlaysOn], plan.Steps.Select(step => step.Action));
        Assert.Equal("the scheduler plays on", plan.Summary);
    }

    [Fact]
    public void ALongTripMorningThatCallsTheCalendarItselfDoesNotStop()
    {
        Assert.True(Slot("06-25 hiru", places: 114).Stops);
        Assert.False(Slot("06-25 asa", places: 114, calls: ["func_longtrip_morning_event", "SeqCallCalendar"]).Stops);
        Assert.False(Slot("06-25 yoake", calls: ["init_everyday"]).Stops);
    }

    [Fact]
    public void ARowItsStartingEventMovesOnNeedsTheRowBeforeToGetThere()
    {
        // Row 21: row 20's Col_e05_002_001m sets 0x1187 and calls the calendar at day_22_hiru; day_23_asa sets 0x1188.
        var time = Time([Slot("06-22 hiru", places: 5), Slot("06-23 asa", on: [Ends])], reachable: false);

        var started = time.Plan(Row("06-23 asa"), started: true);
        var notThere = time.Plan(Row("06-23 asa"), started: false);

        Assert.True(started.Reached, started.Problem);
        Assert.Equal("the calendar call of the event that started it", started.Summary);
        Assert.False(notThere.Reached);
    }

    [Fact]
    public void AScriptedTripNeedsAnOpenPathToTheFieldTheScheduleArrivesOn()
    {
        var slots = new[]
        {
            Slot("06-02 asa", on: [Starts], places: 5, calls: ["startSpecialTravel"]),
            Slot("06-04 yugata", on: [Ends], calls: ["endSpecialTravel"]),
            Slot("06-04 yoru", places: 7),
        };
        // The player is on map 5, the capital's inn (f_0011_001), which travels from the capital's point (f_0001_001).
        TravelPath Path(int needs, string from = "f_0001_001") => new("Grand", 0, 1, from, "f_0150_002", "town", [needs], []);

        var open = Time(slots, reachable: true, [Path(Starts)]).Plan(Row("06-04 yugata"));
        var shut = Time(slots, reachable: true, [Path(0x999)]).Plan(Row("06-04 yugata"));
        var elsewhere = Time(slots, reachable: true, [Path(Starts, from: "f_0004_001")]).Plan(Row("06-04 yugata"));

        Assert.True(open.Reached, open.Problem);
        Assert.Equal(TimeAction.Travel, Assert.Single(open.Steps).Action);
        // A scripted trip's length is the schedule's; it reads no day count (docs/findings/travel-network-static.md#days).
        Assert.Contains("(1 path, 2 days by the schedule)", open.Steps[0].Note, StringComparison.Ordinal);
        Assert.DoesNotContain("travel data", open.Steps[0].Note, StringComparison.Ordinal);
        Assert.False(shut.Reached);
        Assert.Contains("travel map", shut.Problem, StringComparison.Ordinal);
        Assert.False(elsewhere.Reached);
    }

    [Fact]
    public void AScriptedTripTakesAPathFromEitherEndToThePlaceTheScheduleArrivesIn()
    {
        // Row 86's way back: the path joins the capital's point (f_0001_001) to the forest's, and the schedule places the
        // player on another map of the capital. Here the player is on map 7 (f_0150_002) and the schedule places them on
        // map 5, the capital's inn, which travels as the capital.
        var back = new[]
        {
            Slot("06-02 asa", on: [Starts], places: 7, calls: ["startSpecialTravel"]),
            Slot("06-04 yugata", on: [Ends], calls: ["endSpecialTravel"]),
            Slot("06-04 yoru", places: 5),
        };
        // And out: from the inn to map 7, over a path whose point leads to another map of f_0150.
        var outward = new[]
        {
            Slot("06-02 asa", on: [Starts], places: 5, calls: ["startSpecialTravel"]),
            Slot("06-04 yugata", on: [Ends], calls: ["endSpecialTravel"]),
            Slot("06-04 yoru", places: 7),
        };
        TravelPath path = new("Grand", 0, 1, "f_0001_001", "f_0150_003", "town", [Starts], []);

        var reversed = Time(back, reachable: true, [path]).Plan(Row("06-04 yugata"));
        var byPlace = Time(outward, reachable: true, [path]).Plan(Row("06-04 yugata"));

        Assert.True(reversed.Reached, reversed.Problem);
        Assert.StartsWith("f_0150_003 to f_0011_001 (1 path", reversed.Steps[0].Note, StringComparison.Ordinal);
        Assert.True(byPlace.Reached, byPlace.Problem);
    }

    [Fact]
    public void TheFlagsAnEarlierRowsEventSetOpenATripsPath()
    {
        // Row 81's f_0001_003 Col_e11_005_001 sets 0x1b0f, which shows the path row 86's trip takes (story-events.json).
        const int Side = 0x1b0f;
        var slots = new[]
        {
            Slot("06-02 asa", on: [Starts], places: 5, calls: ["startSpecialTravel"]),
            Slot("06-04 yugata", on: [Ends], calls: ["endSpecialTravel"]),
            Slot("06-04 yoru", places: 7),
        };
        StoryRow before = new(0, 0xff, Starts, null,
            [new("f_0001_003.cnut:Col_e11_005_001", "walk-in", "f_0001_003", null, null, [], [], [])]);
        var row = Row("06-04 yugata");
        StoryTriggerRecord record = new("f_0001_003", "collision", "Col_e11_005_001", [], [], [Starts, Side],
            Id: "f_0001_003.cnut:Col_e11_005_001");
        TimeWalks Walks(IReadOnlyList<StoryTriggerRecord> events) => new(
            new GameSchedule(slots), [new("Grand", 0, 1, "f_0001_001", "f_0150_002", "town", [Side], [])], [],
            [before, row], _ => true, map => map switch { 5 => "f_0011_001", 7 => "f_0150_002", _ => null }, events);

        var opened = Walks([record]).Plan(row);
        var shut = Walks([]).Plan(row);

        Assert.True(opened.Reached, opened.Problem);
        Assert.False(shut.Reached);
        Assert.Contains("travel map", shut.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void AfterAScriptedTripTheSchedulerPlaysOnToTheNextSlotThatLoadsAField()
    {
        // The trip ends at yugata, which loads nothing; yoru places the player at the inn, whose bed ends the row's night.
        var slots = new[]
        {
            Slot("06-02 asa", on: [Starts], places: 5, calls: ["startSpecialTravel"]),
            Slot("06-04 yugata", calls: ["endSpecialTravel"]),
            Slot("06-04 yoru", places: 5),
            Slot("06-05 asa", on: [Ends]),
        };
        TravelPath path = new("Grand", 0, 1, "f_0001_001", "f_0011_001", "town", [Starts], []);

        var plan = Time(slots, reachable: true, [path]).Plan(Row("06-05 asa"));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Equal([TimeAction.Travel, TimeAction.Rest], plan.Steps.Select(step => step.Action));
        Assert.Equal(GameTime.Parse("06-04 yoru"), plan.Steps[0].To);
    }

    [Fact]
    public void TheSweepMovesARowOnByTheCallOfTheEventBeforeOnlyWhenThatRowWasReached()
    {
        var (walks, time) = Committed.Value;
        var marked = new RealWalks(
            RealMapsTests.DataFolder(), walks.World, archive: null,
            [new("f_0001_003", "collision", "Col_e05_002_001m", [0x1186], [0x1187], [0x1187], Calendar: true)]);
        RowWalk Twenty(bool reached) => new(20, 0x1187, "walk-in", 3, true, reached, 1_000, 2, 0, "");
        RowWalk twentyOne = new(21, 0x1188, "calendar", null, false, false, 0, 0, 0, "no field event ends it (calendar)");

        var reached = Sweep.Simulate([Twenty(true), twentyOne], marked, time, []);
        var stuck = Sweep.Simulate([Twenty(false), twentyOne], marked, time, []);

        Assert.True(reached[1].Reached, reached[1].Reason);
        Assert.Equal("the calendar call of the event that started it", reached[1].Reason);
        Assert.False(stuck[1].Reached);
        Assert.Contains("wasn't reached", stuck[1].Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWalkedToItsCalendarCallNeedsThatWalkToGetThere()
    {
        var time = Time([Slot("06-02 hiru", places: 5), Slot("06-02 yugata", on: [Ends])], reachable: true);

        var walked = time.Plan(Row("06-02 yugata"), walk: (5, true));
        var stopped = time.Plan(Row("06-02 yugata"), walk: (5, false));

        Assert.True(walked.Reached, walked.Problem);
        Assert.Equal([TimeAction.CalendarCall], walked.Steps.Select(step => step.Action));
        Assert.False(stopped.Reached);
    }

    [Fact]
    public void Day24sMorningSets0x118bThroughElectionRankSetFlagAndEndsRow24()
    {
        var (walks, time) = Committed.Value;
        var morning = GameTime.Parse("06-24 asa");

        // schedule.json's "on" leaves 0x118b out: day_24_asa passes it to ElectionRank_Set_flag, an engine call
        // (docs/findings/chapter3-story-steps-static.md#what-sets-0x118b).
        Assert.Contains(0x118b, GameSchedule.Load(Path.Combine(RealMapsTests.DataFolder(), "calendar", "schedule.json")).At(morning)!.On);
        var row = walks.Rows.Single(row => row.Row == 24);
        Assert.Equal(0x118b, row.Target);
        Assert.Equal("06-24 asa", Assert.Single(row.Setters).When);
        var plan = time.Plan(walks.CalendarCalls(row));
        Assert.True(plan.Reached, plan.Problem);
        // Row 25 starts at that slot and runs to day_24_hiru, which sets 0x118c.
        var next = time.Plan(walks.CalendarCalls(walks.Rows.Single(row => row.Row == 25)));
        Assert.True(next.Reached, next.Problem);
    }

    [Fact]
    public void AnEngineFlagSetsSlotThatNoLongerMakesTheCallIsRefused()
    {
        var slot = new ScheduleSlot(GameTime.Parse("06-24 asa"), [], [], null, ["common_asa"]);

        Assert.Throws<InvalidDataException>(() => EngineFlagSets.With(slot));
        Assert.Contains(0x118b, EngineFlagSets.With(slot with { Calls = [EngineFlagSets.Call] }).On);
        var other = slot with { At = GameTime.Parse("06-25 asa") };
        Assert.Same(other, EngineFlagSets.With(other));
    }

    [Fact]
    public void ASlotThatDoesNotSetTheRowsEndLeavesItUnreached()
    {
        var plan = Time([Slot("06-02 asa", on: [Starts], places: 5), Slot("06-02 gozen", on: [0x555])], reachable: true)
            .Plan(Row("06-02 gozen"));

        Assert.False(plan.Reached);
        Assert.Contains("doesn't set 0x101", plan.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDungeonClearEndsItsRowOnlyOnceTheLastStageIsWalked()
    {
        var row = new StoryRow(18, 0x1184, 0x1185, null,
            [new("*:common_D4_clear_yoru#1:+0x1184", "call", null, null, null, [], [], [])]);
        var time = Time([], reachable: true);

        Assert.True(TimeWalks.Applies(row));
        Assert.True(time.Plan(row, cleared: true).Reached);
        Assert.False(time.Plan(row, cleared: false).Reached);
    }

    [Fact]
    public void ARowAFieldEventEndsIsNotSimulated()
    {
        var walked = new StoryRow(2, 0x1168, 0x116a, null,
            [new("f_0001_003:Col_e02_002_002m", "walk-in", "f_0001_003", "volume", "Col_e02_002_002m", [], [], [])]);

        Assert.False(TimeWalks.Applies(walked));
        Assert.True(TimeWalks.Applies(Row("06-03 asa")));
    }

    [Fact]
    public void TheSweepSimulatesRowsTimeEndsAndCountsThemApart()
    {
        var (walks, time) = Committed.Value;
        RowWalk[] rows =
        [
            new(2, 0x116a, "walk-in", 3, true, true, 13_600, 2, 0, ""),
            new(4, 0x116e, "calendar", null, false, false, 0, 0, 0, "no field event ends it (calendar)"),
            new(18, 0x1185, "call", null, false, false, 0, 0, 0, "no field event ends it (call)"),
        ];
        StageWalk Last(bool reached) => new(StageWalks.LastFlag, 17, "walk-in", 176, 176, 176, reached, 1, 1, "");

        var cleared = Sweep.Simulate(rows, walks, time, [Last(true)]);
        var stuck = Sweep.Simulate(rows, walks, time, [Last(false)]);
        var table = CoverageTable.Of(cleared, [], "548ddc95", "follow-the-mod");

        Assert.Equal([false, true, true], cleared.Select(row => row.Simulated));
        Assert.Equal([true, true, true], cleared.Select(row => row.Reached));
        Assert.False(stuck[2].Reached);
        Assert.Contains("travel f_0001_001 to f_0150_002", cleared[1].Reason, StringComparison.Ordinal);
        Assert.Contains("1 of 3 rows reached by a walk (33%); 1 of the 1 with a field walk (100%). 2 of the 2 that time ends are reached in simulation (100%).", table, StringComparison.Ordinal);
        Assert.Contains("Rows 1 to 28: 1 reached by a walk, 2 in simulation, 0 not reached.", table, StringComparison.Ordinal);
        Assert.Contains("| 4 | 0x116e | calendar | - | reached in simulation |", table, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWithACalendarCallIsNotSimulatedPastAWalkThatNeverRan()
    {
        var (walks, time) = Committed.Value;
        var withCall = new RealWalks(
            RealMapsTests.DataFolder(), walks.World, archive: null,
            [new("f_0011_007", "prompt", "Col_e02_003_001", [0x116a], [0x116b], [0x116b], Calendar: true)]);
        RowWalk[] rows = [new(3, 0x116c, "calendar, by interact", null, false, false, 0, 0, 0, "no arrival reaches it")];

        var row = Assert.Single(Sweep.Simulate(rows, withCall, time, []));

        Assert.True(row.Simulated);
        Assert.False(row.Reached);
        Assert.Contains("calendar call", row.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowIsStartedByACallWhenTheEventThatSetsItsStartFlagCallsTheCalendar()
    {
        var (walks, _) = Committed.Value;
        // Both marked calendar in story-events.json; the door's call is on a branch that sets nothing (#2326).
        var marked = new RealWalks(
            RealMapsTests.DataFolder(), walks.World, archive: null,
            [
                new("f_0001_003", "collision", "Col_e05_002_001m", [0x1186], [0x1187], [0x1187], Calendar: true),
                new("door_0001_002", "door", "KING02_INN01", [], [], [0x1176, 0x17a], Calendar: true, CalledWith: []),
            ]);
        StoryRow Starting(int row, int starts, int ends) =>
            new(row, starts, ends, null, [new("schedule:day", "calendar", null, null, null, [], [], [], When: "06-23 asa")]);

        Assert.True(marked.StartedByCall(Starting(21, 0x1187, 0x1188)));
        Assert.False(marked.StartedByCall(Starting(10, 0x1176, 0x1177)));
        Assert.False(walks.StartedByCall(Starting(21, 0x1187, 0x1188)));
    }

    private static StoryRow Row(string when) =>
        new(1, Starts, Ends, null, [new("schedule:day", "calendar", null, null, null, [], [], [], When: when)]);

    // A slot that places the player loads a field, as Func_CallField_MapID does.
    private static ScheduleSlot Slot(string at, int[]? on = null, int? places = null, string[]? calls = null) =>
        new(GameTime.Parse(at), on ?? [], [], places, calls ?? [], LoadsField: places is not null);

    private static TimeWalks Time(IEnumerable<ScheduleSlot> slots, bool reachable, IReadOnlyList<TravelPath>? paths = null) =>
        new(new GameSchedule(slots), paths ?? [],
            [new RestSpot(5, "f_0011_001", new PlacedThing("collision_003", ThingKind.Trigger, 0, 0, 0, Prompt: true), "Col_Bed")],
            [Row("06-02 asa")], _ => reachable, map => map switch { 5 => "f_0011_001", 7 => "f_0150_002", _ => null });
}
