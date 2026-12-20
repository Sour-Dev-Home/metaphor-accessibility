namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Rows only the calendar ends (#1871): one walks to the field event that calls the calendar while the row is
/// current. Row 3's is <c>f_0011_007</c>'s <c>Col_e02_003_001</c>, a prompt volume that needs <c>0x116a</c> and calls
/// <c>SeqCallCalendar()</c> (<c>story-events.json</c>, docs/findings/story-events-from-scripts-static.md steps 1 and 2,
/// game build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class CalendarRowWalksTests
{
    private static readonly StoryTriggerRecord RowThreesCall =
        new("f_0011_007", "prompt", "Col_e02_003_001", [0x116a], [0x116b], [0x116b], Calendar: true);

    [Fact]
    public void ARowOnlyTheCalendarEndsTakesTheEventThatCallsItWhileTheRowIsCurrentAsASetter()
    {
        var walks = Walks([RowThreesCall]);

        var row = walks.CalendarCalls(walks.Rows.Single(any => any.Row == 3));

        var call = Assert.Single(row.Setters, setter => setter.CallsCalendar);
        Assert.Equal(("f_0011_007", "Col_e02_003_001", TriggerKind.Interact), (call.Field, call.Key, call.Walk));
        Assert.Equal([0x116a], call.Needs);
        Assert.Equal([0x116b], call.NeedsOff);
        Assert.Contains(row.Setters, setter => setter.Trigger == "calendar");
    }

    [Fact]
    public void AnEventThatDoesNotCallTheCalendarOrNeedTheRowsFlagGivesNoWalk()
    {
        var walks = Walks([
            RowThreesCall with { Calendar = false },
            RowThreesCall with { Needs = [0x1168] },
        ]);
        var three = walks.Rows.Single(row => row.Row == 3);

        var plan = walks.Plan(three);

        Assert.Same(three, walks.CalendarCalls(three));
        Assert.Null(plan.Goal);
        Assert.Contains("calendar", plan.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowAFieldEventEndsTakesNoCalendarCall()
    {
        // Row 2 ends by f_0001_003's walk-in; an event that needs its flag and calls the calendar doesn't join it.
        var walks = Walks([RowThreesCall with { Needs = [0x1168] }]);
        var two = walks.Rows.Single(row => row.Row == 2);

        Assert.Same(two, walks.CalendarCalls(two));
    }

    [Fact]
    public void TheSweepNamesARowWalkedToItsCalendarCall()
    {
        var walks = Walks([RowThreesCall]);
        var row = walks.CalendarCalls(walks.Rows.Single(any => any.Row == 3));
        var call = row.Setters.Single(setter => setter.CallsCalendar);

        Assert.Equal("calendar, by interact", Sweep.Trigger(new(row, call, new(row.Target, 26, 0, 0), null, null)));
        Assert.Equal("calendar", Sweep.Trigger(new(walks.Rows.Single(any => any.Row == 3), null, null, null, "no walk")));
    }

    // On the game's own ground: the plan aims for collision_004 on f_0011_007's map, the walk's flag graph sets row 3's
    // end there, and the player who follows the mod's guidance reaches it.
    [GameArchiveFact]
    public void RowThreeIsWalkedToItsCalendarCallAndReached()
    {
        var game = GameArchive.Find(Environment.GetEnvironmentVariable)!;
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(
            Path.Combine(data, "fields", "maps"), (a, b) => game.Nav(a, b), (a, b) => game.Mesh(a, b));
        var walks = new RealWalks(data, world, game.Open, [RowThreesCall]);

        var plan = walks.Plan(walks.Rows.Single(row => row.Row == 3));

        Assert.True(plan.Goal is not null, plan.Problem);
        Assert.Equal(walks.World.MapsOf("f_0011_007").Single(), plan.Goal.Map);
        Assert.True(plan.Goal.Confirm);
        Assert.Equal(0x116c, plan.Goal.Flag);
        var fixture = walks.Fixture(plan);
        var set = fixture.Flags.Start.ToHashSet();
        Assert.DoesNotContain(0x116b, set);
        Assert.Contains(
            new FlagChange(0x116c, true), fixture.Flags.Effects(plan.Goal.Map, "collision_004", TriggerKind.Interact, set.Contains));
        using var field = VirtualField.Start(fixture, Sweep.Settings);
        var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

        new FollowTheModPlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
    }

    [Fact]
    public void AStageBeforeAMapWhoseRowOnlyTheCalendarEndsStillWaitsOnThatRow()
    {
        // The calendar step after row 3's event lies between map 151 and map 138, as before the row had a walk.
        var stage = new StageWalks(Walks([
            new("f_0150_001", "entry", "init", [], [], [0x3c0c]),
            new("f_0150_004", "entry", "post_fadein_init", [], [0x292c], [0x292c, 0x3c0d]),
            new("f_0150_002", "entry", "pre_fadein_init", [], [], [0x3c0e]),
            RowThreesCall,
        ])).Plans.Single(plan => plan.Flag == 0x3c0d);

        Assert.Null(stage.Goal);
        Assert.Contains("row 3", stage.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStoryEventsSayWhichMapsAnEventLoads()
    {
        // #2377: map 568's post_fadein_init loads map 566's position 0 (story-events.json's `loads`, build 548ddc95).
        var file = Path.Combine(Path.GetTempPath(), $"story-events-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """
            {"events": [
              {"id": "COMMON/field/source/script/init/fini_0161_004.cnut:post_fadein_init", "trigger": "call", "field": "f_0161_004", "needs": [], "needsOff": ["0x3130"], "sets": ["0x3130"], "loads": [{"map": 566, "position": 0}]},
              {"trigger": "walk-in", "field": "f_0153_004", "object": "volume", "key": "e_2", "needs": [], "needsOff": [], "sets": ["0x3c17"], "loads": []}
            ]}
            """);
        try
        {
            var events = StoryData.Events(file);

            Assert.Equal([new Metaphor.Features.Field.MapCall(566, 0)], events[0].Loads);
            Assert.Null(events[1].Loads);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void TheStoryEventsSayWhichEventsCallTheCalendar()
    {
        var file = Path.Combine(Path.GetTempPath(), $"story-events-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """
            {"events": [
              {"trigger": "interact", "field": "f_0011_007", "object": "volume", "key": "Col_e02_003_001", "needs": ["0x116a"], "needsOff": ["0x116b"], "sets": ["0x116b"], "calendar": true, "calendarAlways": true},
              {"trigger": "walk-in", "field": "f_0001_003", "object": "volume", "key": "Col_e02_002_002m", "needs": ["0x1168"], "needsOff": ["0x116a"], "sets": ["0x116a"], "calendar": false},
              {"trigger": "walk-in", "field": "f_0153_004", "object": "volume", "key": "e_2", "needs": [], "needsOff": [], "sets": ["0x3c17"]}
            ]}
            """);
        try
        {
            Assert.Equal([true, false, false], StoryData.Events(file).Select(record => record.Calendar));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void AStoryEventsFileFromBeforeTheBranchesIsRefused()
    {
        // Without calendarAlways the walk can't tell a call on one branch from one on every run (#2326).
        var file = Path.Combine(Path.GetTempPath(), $"story-events-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """
            {"events": [
              {"trigger": "interact", "field": "f_0001_002", "object": "door", "key": "KING02_INN01", "needs": [], "needsOff": [], "sets": ["0x1176"], "calendar": true}
            ]}
            """);
        try
        {
            var error = Assert.Throws<InvalidDataException>(() => StoryData.Events(file));
            Assert.Contains("generate story-events.json again", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ACalendarCallOnAnotherBranchThanTheSetIsNotCalledWithIt()
    {
        // The inn door's shape (#2326): one branch sets 0x1176, another calls the calendar; a block with no branches calls
        // it with every flag it sets.
        var file = Path.Combine(Path.GetTempPath(), $"story-events-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """
            {"events": [
              {"trigger": "interact", "field": "f_0001_002", "object": "door", "key": "KING02_INN01", "needs": [], "needsOff": [], "sets": ["0x1176", "0x17a"], "calendar": true, "calendarAlways": false,
               "branches": [{"sets": ["0x1176", "0x17a"], "clears": [], "scenes": [], "calendar": false}, {"sets": [], "clears": [], "scenes": [], "calendar": true}]},
              {"trigger": "walk-in", "field": "f_0001_003", "object": "volume", "key": "Col_e05_002_001m", "needs": ["0x1186"], "needsOff": ["0x1187"], "sets": ["0x1187"], "calendar": true, "calendarAlways": true, "branches": []},
              {"trigger": "walk-in", "field": "f_0001_004", "object": "volume", "key": "both", "needs": [], "needsOff": [], "sets": ["0xa", "0xb", "0xc"], "calendar": true, "calendarAlways": false,
               "branches": [{"sets": ["0xa"], "calendar": true}, {"sets": ["0xb"], "calendar": true}, {"sets": ["0xc"], "calendar": false}]}
            ]}
            """);
        try
        {
            var events = StoryData.Events(file);

            Assert.False(events[0].CallsCalendarWith(0x1176));
            Assert.True(events[1].CallsCalendarWith(0x1187));
            Assert.True(events[2].CallsCalendarWith(0xa));
            Assert.True(events[2].CallsCalendarWith(0xb));
            Assert.False(events[2].CallsCalendarWith(0xc));
        }
        finally
        {
            File.Delete(file);
        }
    }

    // #1871 row 3: story-triggers.json lists the prompt Col_e02_003_001 as a walk-in collision, so the fake game set
    // 0x116b as the player's body brushed its box, and the prompt was spent before they could confirm in it.
    [Fact]
    public void APromptVolumesStoryTriggerWaitsForAConfirmInItsBox()
    {
        const int Done = 0x116b;
        var world = new InMemoryWorldModel(new WorldMap(1, "Inn", 9001, 1, [new Ground(-500, -500, 500, 500, 0)],
            [new("collision_004", ThingKind.Trigger, 0, 0, 0, Box: new Box(75, 75), Done: Done, Prompt: true)]));
        var graph = new InMemoryFlagGraph([], new FlagEvent(1, "collision_004", TriggerKind.WalkIn, [new FlagChange(Done, true)]));
        var game = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, 0));

        game.Frame([], 20);
        Assert.False(game.Has(Done));

        game.Frame([WalkKeys.Confirm], 20);
        Assert.True(game.Has(Done));
    }

    [Fact]
    public void TheWorldModelMarksAKindTwoVolumeAsAPrompt()
    {
        var walks = Walks([]);
        var map = walks.World.Map(walks.World.MapsOf("f_0011_007").Single())!;

        Assert.True(map.Things.Single(thing => thing.Id == "collision_004").Prompt);
        Assert.Contains(map.Things, thing => thing is { Kind: ThingKind.Trigger, Prompt: false });
    }

    // The review of #1871: the runner's cabin and deck are prompts with a way on (f_0030_001's testCol_CabinToDeck); the
    // player still goes through when walking in.
    [Fact]
    public void APromptWithAWayOnStillLeadsOnWhenWalkedInto()
    {
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Cabin", 9001, 1, [new Ground(-500, -500, 500, 500, 0)],
                [new("collision_010", ThingKind.Trigger, 0, 0, 0, Leads: new Arrival(2, 0, 0, 0), Box: new Box(75, 75), Prompt: true)]),
            new WorldMap(2, "Deck", 9002, 1, [new Ground(-500, -500, 500, 500, 0)], []));
        var game = new FakeFieldGame(world, new InMemoryFlagGraph([]), new Arrival(1, 0, 0, -300));

        for (var frame = 0; frame < 200 && game.Map.Id == 1; frame++)
        {
            game.Frame([0x57], 20);
        }

        Assert.Equal(2, game.Map.Id);
    }

    // #2347 row 67: f_0004_001's collision_025 (Col_Goto_Vehicle, data/fields/maps/f_0004_001.json) is a prompt that
    // leads to the runner and, by row-setters.json, sets 0x11d4. Its game marker stands inside its box, so a walk
    // toward the marker leads on through the box's edge, and the prompt's story has to run as it does on a confirm.
    [Fact]
    public void APromptThatLeadsOnWhenWalkedIntoRunsItsStory()
    {
        const int Boarded = 0x11d4;
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Beach", 9001, 1, [new Ground(-500, -500, 500, 500, 0)],
                [new("collision_025", ThingKind.Trigger, 0, 0, 0, Leads: new Arrival(2, 0, 0, 0), Box: new Box(75, 75), Prompt: true)]),
            new WorldMap(2, "Runner", 9002, 1, [new Ground(-500, -500, 500, 500, 0)], []));
        var graph = new InMemoryFlagGraph([],
            new FlagEvent(1, "collision_025", TriggerKind.Interact, [new FlagChange(Boarded, true)]));
        var game = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, -300));

        for (var frame = 0; frame < 200 && game.Map.Id == 1; frame++)
        {
            game.Frame([0x57], 20);
        }

        Assert.Equal((2, true), (game.Map.Id, game.Has(Boarded)));
    }

    private static RealWalks Walks(IReadOnlyList<StoryTriggerRecord> events)
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(Path.Combine(data, "fields", "maps"), (_, _) => null);
        return new(data, world, archive: null, events);
    }
}
