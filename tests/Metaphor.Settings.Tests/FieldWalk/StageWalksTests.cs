using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>A walk per dungeon flag (#2037): where each stage starts and ends, over the repository's maps, and golden
/// walks of maps 164, 168 and 176 on the game's own ground. The events are <c>story-events.json</c>'s, with only the flags
/// these tests need, made by docs/findings/story-events-from-scripts-static.md steps 1 and 2 (game build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class StageWalksTests
{
    private static readonly StoryTriggerRecord[] Events =
    [
        new("f_0151_007", "collision", "e_1", [], [0x2a16], [0x2903, 0x2a16, 0x3c13]),
        new("f_0151_007", "collision", "e_2", [], [0x2a04], [0x3c14, 0x2a04]),
        new("f_0151_008", "entry", "post_fadein_init", [], [], [0x2a2c, 0x3c15]),
        new("f_0153_001", "entry", "init", [], [], [0x3c16, 0x2906]),
        new("f_0153_009", "entry", "post_fadein_init", [], [0x2b29], [0x2b29, 0x3c1b, 0x117f]),
        new("f_0153_009", "door", "door_0002", [], [0x2b27], [0x2b27, 0x3c1c]),
        new("f_0153_009", "door", "door_0003", [], [0x2b21], [0x3c1d, 0x2b21, 0x2b28, 0x1180, 0x1181]),
        new("f_0153_013", "entry", "init", [], [], [0x3c1e]),
        new("f_0153_013", "collision", "c021", [], [0x2b3b], [0x2b3b, 0x3c1f]),
        new("f_0153_013", "door", "door_0002", [], [0x2b04], [0x2b3a, 0x3c20, 0x2b04]),
        new("f_0153_013", "collision", "c023", [0x2b04], [0x2b3c], [0x2b3c, 0x3c21]),
        new("f_0153_014", "collision", "e_1", [], [0x2b5f], [0x3c22, 0x1183, 0x2b5f]),
        new("f_0153_016", "entry", "init", [], [], [0x3c23]),
        new("f_0153_016", "collision", "e_2", [], [0x2b61], [0x3c24, 0x2b61]),
        new("f_0153_021", "entry", "post_fadein_init", [], [0x2b42], [0x3c25, 0x2b42]),
        new("f_0153_021", "collision", "e_2", [], [0x2b53], [0x2b53]),
    ];

    [Fact]
    public void EveryDungeonFlagOfChapterOneHasAPlan()
    {
        var plans = new StageWalks(Walks(game: null)).Plans;

        Assert.Equal(Enumerable.Range(0x3c0c, 26), plans.Select(plan => plan.Flag));
        Assert.All(plans, plan => Assert.True(plan.Goal is not null || plan.Problem is not null));
    }

    [Fact]
    public void AStageStartsWhereItsFlagWasSetAndEndsAtTheNextFlagsEvent()
    {
        // 0x3c1c: from door_0002 to door_0003, both on map 164.
        var plan = Plan(0x3c1c);

        Assert.Equal((164, -9581.6f), (plan.Start!.Map, plan.Start.Z));
        Assert.Equal((0x3c1d, 164, -6171.2f, true), (plan.Goal!.Flag, plan.Goal.Map, plan.Goal.Z, plan.Goal.Confirm));
        Assert.Contains(0x3c1c, plan.Flags);
        Assert.Contains(0x2b27, plan.Flags);
        Assert.DoesNotContain(0x3c1d, plan.Flags);
        // Row 16's first step, not the ones its later doors set.
        Assert.Contains(0x117e, plan.Flags);
        Assert.DoesNotContain(0x1180, plan.Flags);
    }

    [Fact]
    public void AStageEndedByAMapsEntryIsWalkedThereOverTheMapsBetween()
    {
        // 0x3c1d: from door_0003 on map 164 through 165 and 167 to map 168's entry.
        var plan = Plan(0x3c1d);

        Assert.Equal(("entry", 164, 168), (plan.Trigger, plan.Start!.Map, plan.Goal!.Map));
    }

    [Fact]
    public void AStageWithNoWayToItsEndHasNoWalkAndSaysWhy()
    {
        // 0x3c14: e_2 itself leads into map 146. 0x3c15 and 0x3c19: a calendar step comes first, though ways lead on.
        // 0x3c24: map 172's door_0002 leads on, but the layout gives it no place.
        Assert.Equal("the way on that sets it leads into map 146, whose entry ends it", Plan(0x3c14).Problem);
        Assert.Equal("row 7, which no field event ends, comes before map 156, whose entry ends it", Plan(0x3c15).Problem);
        Assert.Equal("no way on the world model places leads from map 171 to map 176", Plan(0x3c24).Problem);
        Assert.Null(Plan(0x3c15).Goal);
    }

    [Fact]
    public void TheEndingEventsNeedsAreMetAndNoLaterDungeonFlagIsSet()
    {
        // door_0002 of map 164 also sets a later flag here, and the last event needs a flag nothing sets.
        var plans = new StageWalks(Walks(game: null,
        [
            .. Events.SkipLast(1),
            new("f_0153_009", "door", "door_0002", [], [], [0x3c24]),
            new("f_0153_021", "collision", "e_2", [0x2fff], [0x2b53], [0x2b53]),
        ])).Plans;

        Assert.DoesNotContain(0x3c24, plans.Single(plan => plan.Flag == 0x3c1c).Flags);
        var last = plans.Single(plan => plan.Flag == 0x3c25);
        Assert.Equal(17, last.Row);
        Assert.Contains(0x2fff, last.Flags);
    }

    // Map 164 up to its closed door_0002 and from there to door_0003; map 168 to c021, door_0002 and c023; map 176
    // down its narrow path to e_2.
    [GameArchiveFact]
    public void ThePlayerWhoFollowsTheModWalksTheStagesOfMaps164And168And176()
    {
        var stages = new StageWalks(Walks(GameArchive.Find(Environment.GetEnvironmentVariable)));
        foreach (var flag in new[] { 0x3c1b, 0x3c1c, 0x3c1e, 0x3c1f, 0x3c20, 0x3c25 })
        {
            var plan = stages.Plans.Single(plan => plan.Flag == flag);
            Assert.True(plan.Goal is not null, $"0x{flag:x}: {plan.Problem}");
            using var field = VirtualField.Start(stages.Fixture(plan));
            var session = new WalkSession(field, 240_000);

            new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

            Assert.True(session.Reached, $"0x{flag:x}: {session.GaveUp}");
        }
    }

    // #627: the mine from map 140's entry to the volume that starts the timed run's stage on map 145, through the rest area
    // and the boss door (docs/findings/mine-walk-stage-by-stage-static.md, game build 548ddc95).
    [GameArchiveFact]
    public void ThePlayerWhoFollowsTheModWalksTheMineThroughItsRestAreaAndBossDoor()
    {
        var stages = new StageWalks(Walks(GameArchive.Find(Environment.GetEnvironmentVariable),
        [
            new("f_0151_002", "entry", "init", [], [], [0x2902, 0x3c12]),
            new("f_0151_006", "door", "door_0001", [], [0x2a03], [0x2a03, 0x1172]),
            new("f_0151_007", "collision", "e_1", [], [0x2a16], [0x2903, 0x2a16, 0x3c13]),
        ]));
        using var field = VirtualField.Start(stages.Fixture(stages.Plans.Single(plan => plan.Flag == 0x3c12)), Sweep.Settings);
        var session = new WalkSession(field, 600_000);

        new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

        Assert.True(session.Reached, session.GaveUp);
        var crossed = Sweep.Crossed(field.Game);
        Assert.Contains("499 rest menu", crossed, StringComparison.Ordinal);
        Assert.EndsWith("144 door_0001 (-22200, 4000)", crossed, StringComparison.Ordinal);
        var acts = session.Transcript.Where(entry => entry.Kind == EntryKind.Act).Select(entry => entry.Text).ToList();
        Assert.Contains("assumed crossing: map 499's rest menu takes the player to map 144", acts);
        Assert.Contains("assumed crossing: map 144's door_0001 opens on a scene that puts the player at (-23604, 3918)", acts);
    }

    // #2048: map 159 (f_0153_004) with 0x3c17 on top and map 169 (f_0153_014) with 0x3c22, whose markers are on a floor no
    // route reaches (game build 548ddc95): the mod says so, and never that the spot below is the objective. With routes
    // over crossings off: on, they reach it (the tests below).
    [GameArchiveFact]
    public void AMarkerOnAFloorNoRouteReachesIsNeverSaidToBeReached()
    {
        var stages = new StageWalks(Walks(GameArchive.Find(Environment.GetEnvironmentVariable),
        [
            new("f_0153_004", "collision", "e_2", [], [0x2b08], [0x3c17]),
            new("f_0153_004", "collision", "e_3", [], [0x2b0a], [0x3c18]),
            new("f_0153_014", "collision", "e_1", [], [0x2b5f], [0x3c22]),
            new("f_0153_016", "entry", "init", [], [], [0x3c23]),
        ]));
        foreach (var flag in new[] { 0x3c17, 0x3c22 })
        {
            var plan = stages.Plans.Single(plan => plan.Flag == flag);
            using var field = VirtualField.Start(stages.Fixture(plan), CrossingsOff);
            var session = new WalkSession(field, 150_000);

            new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

            var said = session.Transcript.Where(entry => entry.Kind == EntryKind.Said).Select(entry => entry.Text).ToList();
            Assert.Contains(Beacon.PartWayText, said);
            Assert.DoesNotContain("Reached " + ObjectiveGuide.TargetName, said);
            Assert.DoesNotContain(ObjectiveGuide.ArrivedText, said);
        }
    }

    private const string CrossingsOff = """{"field":{"routeCrossings":false}}""";

    // #2054: map 159 (f_0153_004) with 0x3c17: on top, the floor breaks before the volume that ends the flag, and the
    // game's own dash jump crosses it. The mod leads to the spot and says so, and the player's confirm there is what crosses.
    [GameArchiveFact]
    public void WithRoutesOverCrossingsThePlayerIsToldOfTheBreakAndCrossesIt()
    {
        var stages = new StageWalks(Walks(GameArchive.Find(Environment.GetEnvironmentVariable),
        [
            new("f_0153_004", "collision", "e_2", [], [0x2b08], [0x3c17]),
            new("f_0153_004", "collision", "e_3", [], [0x2b0a], [0x3c18]),
        ]));
        using var field = VirtualField.Start(stages.Fixture(stages.Plans.Single(plan => plan.Flag == 0x3c17)), Sweep.Settings);
        var session = new WalkSession(field, 240_000);

        new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Equal("159 in_1 (1388, 6693)", Sweep.Crossed(field.Game));
        var said = session.Transcript.Where(entry => entry.Kind == EntryKind.Said).Select(entry => entry.Text).ToList();
        Assert.Single(said, Beacon.CrossingText);
        Assert.DoesNotContain("Reached " + ObjectiveGuide.TargetName, said);
        Assert.Single(session.Transcript, entry => entry.Text.StartsWith("assumed crossing: map 159", StringComparison.Ordinal));
    }

    // #2102: map 167 (f_0153_012) with 0x3c1d, from where map 165's door leads: the marker stands past the upper floor's edge,
    // beside the door to map 168, right over the arrival. The way up goes over four of the game's jumps.
    [GameArchiveFact]
    public void WithRoutesOverCrossingsThePlayerGetsUpMap167()
    {
        var walks = Walks(GameArchive.Find(Environment.GetEnvironmentVariable));
        var stages = new StageWalks(walks);
        var plan = stages.Plans.Single(plan => plan.Flag == 0x3c1d) with { Start = walks.World.Arrivals(167)[0] };
        using var field = VirtualField.Start(stages.Fixture(plan), Sweep.Settings);
        var session = new WalkSession(field, 600_000);

        new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Equal(
            "167 down_12 (14605, -11404), 167 down_003 (11597, -7641), 167 down_001 (14530, -5017), 167 up_011 (14818, -3603)",
            Sweep.Crossed(field.Game));
        var said = session.Transcript.Where(entry => entry.Kind == EntryKind.Said).Select(entry => entry.Text).ToList();
        Assert.Equal(3, said.Count(line => line == Beacon.JumpDownText));
        Assert.Single(said, Beacon.JumpUpText);
    }

    // #1580: map 169 (f_0153_014) with 0x3c22: the stair's head is 50 units short of the upper floor, where the exit to map
    // 171 is. The mod leads over it as over any floor, and the walk names the hole it assumed the player walks over.
    [GameArchiveFact]
    public void WithRoutesOverCrossingsThePlayerWalksOverTheHoleAtMap169sStairHead()
    {
        var stages = new StageWalks(Walks(GameArchive.Find(Environment.GetEnvironmentVariable),
        [
            new("f_0153_014", "collision", "e_1", [], [0x2b5f], [0x3c22]),
            new("f_0153_016", "entry", "init", [], [], [0x3c23]),
        ]));
        using var field = VirtualField.Start(stages.Fixture(stages.Plans.Single(plan => plan.Flag == 0x3c22)), Sweep.Settings);
        var session = new WalkSession(field, 400_000);

        new FollowTheModPlayer(maxPresses: Sweep.StagePresses).Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.StartsWith("169 hole (", Sweep.Crossed(field.Game), StringComparison.Ordinal);
        var said = session.Transcript.Where(entry => entry.Kind == EntryKind.Said).Select(entry => entry.Text).ToList();
        Assert.DoesNotContain(Beacon.CrossingText, said);
        Assert.Contains(session.Transcript, entry => entry.Text.StartsWith("assumed crossing: map 169's hole in the floor lets the player walk", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTableListsEachFlagsWalk()
    {
        StageWalk[] stages =
        [
            new(0x3c1c, 16, "interact", 164, 164, 164, true, 25_900, 3, ""),
            new(0x3c12, 7, "walk-in", 140, 145, 143, false, 600_000, 9, "the time budget ran out", "143 in_1 (-19600, -796)"),
            new(0x3c15, 7, "entry", null, null, null, false, 0, 0, "no way on"),
        ];

        var table = CoverageTable.Of([], [], "548ddc95", "follow-the-mod", storyEvents: true, stages);

        Assert.Contains("1 of 3 flags reached (33%); 1 of the 2 with a field walk (50%).", table, StringComparison.Ordinal);
        Assert.Contains("| 0x3c12 | 7 | walk-in | 140 | 145 | failed | 143 | 600.0 | 9 | 143 in_1 (-19600, -796) | the time budget ran out |", table, StringComparison.Ordinal);
        Assert.Contains("| 0x3c15 | 7 | entry | - | - | no walk | - | - | 0 |  | no way on |", table, StringComparison.Ordinal);
    }

    [Fact]
    public void AStageThatEndsOnTheArrivalTheStageBeforeReachedCountsAsReached()
    {
        // #2377: map 572's entry script sets 0x3c5c and moves the player to map 569, whose entry sets 0x3c5e at once.
        var plan = new StagePlan(0x3c5c, 89, "entry", null, null, [], "moves the player to map 569, whose entry ends it",
            OnArrival: true);
        var walked = new StageWalk(0x3c5d, 89, "entry", 569, 572, 569, true, 60_000, 3, "");
        var failed = walked with { Reached = false };

        var arrived = Sweep.Unwalked(plan, [walked]);
        var table = CoverageTable.Of([], [], "548ddc95", "follow-the-mod", storyEvents: true, [walked, arrived]);

        Assert.True(arrived.Reached);
        Assert.False(Sweep.Unwalked(plan, [failed]).Reached);
        Assert.False(Sweep.Unwalked(plan with { OnArrival = false }, [walked]).Reached);
        Assert.Contains("2 of 2 flags reached (100%), 1 on the arrival the stage before reached, with nothing to walk; 1 of the 1 with a field walk (100%).", table, StringComparison.Ordinal);
        Assert.Contains("| 0x3c5c | 89 | entry | - | - | reached on arrival | - | - | 0 |  | moves the player to map 569, whose entry ends it |", table, StringComparison.Ordinal);
    }

    private static StagePlan Plan(int flag) => new StageWalks(Walks(game: null)).Plans.Single(plan => plan.Flag == flag);

    private static RealWalks Walks(GameArchive? game, IReadOnlyList<StoryTriggerRecord>? events = null)
    {
        var data = RealMapsTests.DataFolder();
        var world = FieldFilesWorld.Load(
            Path.Combine(data, "fields", "maps"), (a, b) => game?.Nav(a, b), (a, b) => game?.Mesh(a, b));
        return new(data, world, game is null ? null : game.Open, events ?? Events);
    }
}
