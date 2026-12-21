using System.Text.Json;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk's players, transcript and summary (#1871): the follow-the-mod player, who hears only the
/// mod, reaches each test map's target; with the guidance broken it fails and the summary says why; the scripted route
/// reaches every target over the ground. These are the golden walks the full check runs.</summary>
[Trait("Category", "Unit")]
public sealed class FieldWalkPlayerTests
{
    [Theory]
    [InlineData("tower")]
    [InlineData("square")]
    [InlineData("bend")]
    public void FollowingOnlyTheModReachesTheRowsTarget(string map)
    {
        var report = FieldWalks.Run(map, new FollowTheModPlayer());

        Assert.True(report.Summary.Reached, report.Summary.ToText());
        Assert.Null(report.Summary.Why);
        Assert.Equal(0, report.Summary.Bumps);
    }

    [Fact]
    public void TheBendsBeepTurnsAtItsRoutePoint()
    {
        var report = FieldWalks.Run("bend", new FollowTheModPlayer());

        Assert.Equal(1, report.Summary.RoutePoints);
        Assert.Equal(1, report.Summary.ObjectivePresses);
    }

    [Fact]
    public void WithItsGuidanceBrokenThePlayerFailsAndTheSummarySaysWhy()
    {
        var report = FieldWalks.Run("bend-broken", new FollowTheModPlayer(), budgetMilliseconds: 20_000);

        var summary = report.Summary;
        Assert.False(summary.Reached);
        Assert.Equal(20_000, summary.Milliseconds);
        Assert.InRange(summary.Bumps, 5, int.MaxValue);
        Assert.InRange(summary.DeadEnds, 1, int.MaxValue);
        Assert.StartsWith("the 20 s budget ran out; the guidance led into walls: ", summary.Why);
        // No door was heard of, so no bump is taken for one.
        Assert.DoesNotContain(report.Transcript, entry => entry.Text.Contains("door", StringComparison.Ordinal));
        // It never got past the hall's west wall, at x 100.
        Assert.InRange(summary.X, -100, 100);
    }

    [Theory]
    [InlineData("tower")]
    [InlineData("square")]
    [InlineData("bend")]
    [InlineData("bend-broken")]
    public void TheShortestRouteReachesEveryTarget(string map)
    {
        var report = FieldWalks.Run(map, new ScriptedRoutePlayer());

        Assert.True(report.Summary.Reached, report.Summary.ToText());
    }

    // #1871 rows 11-13: the marker stands short of a door with no way on (f_0153_004's door_0001) whose script moves the
    // story on. At "Already at the objective" the player turns the nearby list to doors, has the mod guide to the
    // nearest and confirms there, and the door's script runs though it leads nowhere.
    [Fact]
    public void AtTheObjectiveWithNothingAheadThePlayerHasTheModGuideToTheNearestDoor()
    {
        var square = TestMaps.Square with
        {
            World = new InMemoryWorldModel(new WorldMap(
                3, "Market Square", 9002, 1, [new Ground(-500, -500, 500, 1200, 0)],
                [new PlacedThing("gate-0", ThingKind.Door, 0, 0, 1000)])),
            Flags = new InMemoryFlagGraph(
                [TestMaps.EnterTheInn],
                new FlagEvent(3, "gate-0", TriggerKind.Interact, [new FlagChange(TestMaps.SpeakToTheInnkeeper, true)])),
            Goal = new WalkGoal(TestMaps.SpeakToTheInnkeeper, 3, 0, 1000, Confirm: true),
        };
        using var field = VirtualField.Start(square);
        var session = new WalkSession(field, 60_000);

        new FollowTheModPlayer().Play(session);

        var summary = WalkSummary.Of("square", "follow-the-mod", session);
        Assert.True(summary.Reached, summary.ToText());
        Assert.Contains(session.Transcript, entry => entry.Text.StartsWith("Guiding to Door", StringComparison.Ordinal));
    }

    // #2037: map 168's marker stands about 190 units short of the middle of its volume (c023), no door near.
    [Fact]
    public void AtTheObjectiveWithNothingThereAndNoDoorThePlayerWalksOn()
    {
        var square = TestMaps.Square with
        {
            World = new InMemoryWorldModel(new WorldMap(
                3, "Market Square", 9002, 1, [new Ground(-500, -500, 500, 1200, 0)],
                [new PlacedThing("scene-0", ThingKind.Trigger, 0, 0, 650, Radius: 100)])),
            Flags = new InMemoryFlagGraph(
                [TestMaps.EnterTheInn],
                new FlagEvent(3, "scene-0", TriggerKind.WalkIn, [new FlagChange(TestMaps.SpeakToTheInnkeeper, true)])),
            Goal = new WalkGoal(TestMaps.SpeakToTheInnkeeper, 3, 0, 650),
        };
        using var field = VirtualField.Start(square);
        var session = new WalkSession(field, 60_000);

        new FollowTheModPlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Equal("walked on 1 times from where the mod said it was there", Sweep.WalkedOn(session));
    }

    [Fact]
    public void ThePlayerWalksOnOnlySoOftenAndAsksAsOftenAsItMay()
    {
        var square = TestMaps.Square with
        {
            World = new InMemoryWorldModel(new WorldMap(3, "Market Square", 9002, 1, [new Ground(-500, -500, 500, 1200, 0)], [])),
            Flags = new InMemoryFlagGraph([TestMaps.EnterTheInn]),
        };
        using var field = VirtualField.Start(square);
        var session = new WalkSession(field, 300_000);

        new FollowTheModPlayer(maxPresses: 20).Play(session);

        Assert.Equal("pressed O 20 times without arriving", session.GaveUp);
        Assert.Equal(FollowTheModPlayer.MaxWalkOns, session.Transcript.Count(entry => entry.Text.EndsWith(FollowTheModPlayer.WalksOn, StringComparison.Ordinal)));
    }

    // #2037: a closed door across the way. The follower hears it is in reach, bumps into it and opens it; the route
    // player opens it once it holds it up.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APlayerOpensTheClosedDoorAcrossTheWay(bool follows)
    {
        var hall = TestMaps.Square with
        {
            World = new InMemoryWorldModel(new WorldMap(
                3, "Market Square", 9002, 1, [new Ground(-100, -200, 100, 1200, 0)],
                [
                    new PlacedThing("gate-0", ThingKind.Door, 0, 0, 400),
                    new PlacedThing("scene-0", ThingKind.Trigger, 0, 0, 1000, Radius: 100),
                ])),
            Flags = new InMemoryFlagGraph(
                [TestMaps.EnterTheInn],
                new FlagEvent(3, "scene-0", TriggerKind.WalkIn, [new FlagChange(TestMaps.SpeakToTheInnkeeper, true)])),
            Waypoints = [(3, 0, 0, 1000)],
            Goal = new WalkGoal(TestMaps.SpeakToTheInnkeeper, 3, 0, 1000),
        };
        using var field = VirtualField.Start(hall);
        var session = new WalkSession(field, 60_000);

        IWalkPlayer player = follows ? new FollowTheModPlayer() : new ScriptedRoutePlayer();
        player.Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Contains(session.Transcript, entry => entry.Text.Contains("door", StringComparison.OrdinalIgnoreCase) &&
            entry.Text.Contains("confirms", StringComparison.Ordinal));
    }

    // #2037: a door that leads to another map stands beside the way: both players go past it.
    [Theory]
    [InlineData(true, 60)]
    [InlineData(true, 90)]
    [InlineData(false, 60)]
    [InlineData(false, 90)]
    public void APlayerWalksPastADoorThatLeadsAway(bool follows, float x)
    {
        var hall = TestMaps.Square with
        {
            World = new InMemoryWorldModel(
                new WorldMap(3, "Market Square", 9002, 1, [new Ground(-150, -200, 150, 1200, 0)],
                    [
                        new PlacedThing("door-0", ThingKind.Door, x, 0, 400, Leads: new Arrival(4, 0, 0, 50)),
                        new PlacedThing("scene-0", ThingKind.Trigger, 0, 0, 1000, Radius: 100),
                    ]),
                new WorldMap(4, "Wayfarer Inn", 9002, 2, [new Ground(-300, 0, 300, 600, 0)], [])),
            Flags = new InMemoryFlagGraph(
                [TestMaps.EnterTheInn],
                new FlagEvent(3, "scene-0", TriggerKind.WalkIn, [new FlagChange(TestMaps.SpeakToTheInnkeeper, true)])),
            Waypoints = [(3, 0, 0, 1000)],
            Goal = new WalkGoal(TestMaps.SpeakToTheInnkeeper, 3, 0, 1000),
        };
        using var field = VirtualField.Start(hall);
        var session = new WalkSession(field, 60_000);

        IWalkPlayer player = follows ? new FollowTheModPlayer() : new ScriptedRoutePlayer();
        player.Play(session);

        Assert.True(session.Reached, session.GaveUp);
    }

    // #1871 row 9: at an edge goal (the inn's door, its marker inside) the mod says it is as near as the cells go. The
    // player confirms there and on the next door the mod says is in reach; a door in reach before that it walks past.
    [Fact]
    public void AtAnEdgeGoalThePlayerTriesTheDoorTheModSaysIsInReach()
    {
        var seat = new ScriptedSeat(
            ["Guiding to the objective"],
            ["Door to the inn, in reach"],
            [Beacon.NearestText + "the objective"],
            ["Front door, in reach"]);

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal([3, 4], seat.ConfirmedAt);
    }

    // The rest area (#1871): the objective key names the menu on the screen, whose way out the player takes.
    [Fact]
    public void ToldToUseAMenuThePlayerTakesItsWayOut()
    {
        var seat = new ScriptedSeat(["Guiding to the objective"], ["Use the rest menu"]);

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal([2], seat.ConfirmedAt);
    }

    // #2054: the mod said "Crossing here" because a break lies ahead: the fake game takes the player over only on their
    // confirm in the spot, facing the landing, and the transcript and the sweep's column say it did.
    private static FakeFieldGame AtTheBreak(params int[] flags) => new(
        new InMemoryWorldModel(new WorldMap(
            9, "Broken Hall", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1400, 300, 2000, 0)],
            [new PlacedThing("in_1", ThingKind.Crossing, 0, 0, 900, Box: new Box(100, 100), Requires: 0x2b54, Rise: 100,
                Lands: new Arrival(9, 0, 0, 1500))])),
        new InMemoryFlagGraph(flags), new Arrival(9, 0, 0, 500));

    [Fact]
    public void AnActionSpotTakesThePlayerOverOnTheirConfirmAlone()
    {
        var game = AtTheBreak(0x2b54);

        game.Frame([WalkKeys.Confirm], 20);
        Assert.Equal(500, game.Z);
        for (var i = 0; i < 200; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }
        Assert.InRange(game.Z, 950, 1000);
        Assert.Empty(game.Crossed);

        game.Frame([WalkKeys.Confirm], 20);

        Assert.Equal(1500, game.Z);
        Assert.False(game.Reads.InFreeRoam());
        Assert.Equal("9 in_1 (0, 900)", Sweep.Crossed(game));
    }

    // #2387: a kind 6 spot (map 223's climb) jumps the player over as soon as they walk into it, with no confirm.
    [Fact]
    public void AJumpOnEntryTakesThePlayerOverWhenTheyWalkIn()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(
                9, "Climb", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1400, 300, 2000, 0)],
                [new PlacedThing("j1", ThingKind.Crossing, 0, 0, 900, Box: new Box(100, 100), Rise: 100,
                    Lands: new Arrival(9, 0, 0, 1500), Auto: true)])),
            new InMemoryFlagGraph([]), new Arrival(9, 0, 0, 500));

        for (var i = 0; i < 200 && game.Crossed.Count == 0; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }

        Assert.Equal(1500, game.Z);
        Assert.Equal("9 j1 (0, 900)", Sweep.Crossed(game));
    }

    // #2438: a move on entry that waits for a story flag (map 333's warps) doesn't move the player while it is unset.
    [Fact]
    public void AJumpOnEntryThatWaitsForAFlagDoesNothingWithoutIt()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(
                9, "Climb", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1400, 300, 2000, 0)],
                [new PlacedThing("j1", ThingKind.Crossing, 0, 0, 900, Box: new Box(100, 100), Rise: 100,
                    Lands: new Arrival(9, 0, 0, 1500), Auto: true, Requires: 0x1234)])),
            new InMemoryFlagGraph([]), new Arrival(9, 0, 0, 500));

        for (var i = 0; i < 200; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }

        Assert.Empty(game.Crossed);
        Assert.True(game.Z < 1400);
    }

    // #2394: the route keeps out of a jump-off spot (map 223's o_j: a kind 6 spot that lands on no walkable area) and walks
    // round it. Without the mark the same spot is walked into, and the jump starts.
    [Fact]
    public void TheRouteWalksRoundAJumpOffSpot()
    {
        var hall = TestMaps.Square with
        {
            World = new InMemoryWorldModel(new WorldMap(
                3, "Market Square", 9002, 1, [new Ground(-600, -200, 600, 1200, 0)],
                [
                    new PlacedThing("o_j1", ThingKind.Crossing, 0, 0, 500, Box: new Box(300, 100), Rise: 500,
                        Lands: new Arrival(3, 0, 0, 100), Auto: true, JumpsOff: true),
                    new PlacedThing("scene-0", ThingKind.Trigger, 0, 0, 1000, Radius: 100),
                ])),
            Flags = new InMemoryFlagGraph(
                [TestMaps.EnterTheInn],
                new FlagEvent(3, "scene-0", TriggerKind.WalkIn, [new FlagChange(TestMaps.SpeakToTheInnkeeper, true)])),
            Waypoints = [(3, 0, 0, 1000)],
            Goal = new WalkGoal(TestMaps.SpeakToTheInnkeeper, 3, 0, 1000),
        };
        using var field = VirtualField.Start(hall);
        var session = new WalkSession(field, 60_000);

        new ScriptedRoutePlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Empty(session.Game.Crossed);
    }

    // A confirm in a jump on entry's box does nothing: the game starts it on entry alone.
    [Fact]
    public void AConfirmInAJumpOnEntrysBoxDoesNotCross()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(
                9, "Climb", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1400, 300, 2000, 0)],
                [new PlacedThing("j1", ThingKind.Crossing, 0, 0, 900, Box: new Box(100, 100), Rise: 100,
                    Lands: new Arrival(9, 0, 0, 1500), Auto: true)])),
            new InMemoryFlagGraph([]), new Arrival(9, 0, 0, 900));

        game.Frame([WalkKeys.Confirm], 20);

        Assert.Equal(900, game.Z);
        Assert.Empty(game.Crossed);
    }

    // A hole the world model lists (#1580, map 169's stair head) is walked over, and the walk names it; one it doesn't stops
    // the player.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AListedHoleInTheFloorIsWalkedOverAndNamed(bool listed)
    {
        var map = new WorldMap(
            9, "Stair Head", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1050, 300, 2000, 0)], [])
        {
            Holes = listed ? [new(new(0, 0, 1000), new(0, 0, 1050))] : [],
        };
        var game = new FakeFieldGame(new InMemoryWorldModel(map), new InMemoryFlagGraph([]), new Arrival(9, 0, 0, 900));

        for (var i = 0; i < 100; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }

        Assert.Equal(listed, game.Z > 1050);
        Assert.Equal(listed ? "9 hole (0, 1000)" : "", Sweep.Crossed(game));
        Assert.True(game.Reads.InFreeRoam());
    }

    [Fact]
    public void AHoleThePlayerBacksOutOfIsNotCrossedAndOneCrossedIsNamedOnce()
    {
        var map = new WorldMap(
            9, "Stair Head", 9002, 1, [new Ground(-300, 0, 300, 1000, 0), new Ground(-300, 1050, 300, 2000, 0)], [])
        {
            Holes = [new(new(0, 0, 1000), new(0, 0, 1050))],
        };
        var game = new FakeFieldGame(new InMemoryWorldModel(map), new InMemoryFlagGraph([]), new Arrival(9, 0, 0, 900));
        void Until(int key, Func<bool> there)
        {
            for (var i = 0; i < 500 && !there(); i++)
            {
                game.Frame([key], 5);
            }
            Assert.True(there());
        }

        Until(WalkKeys.W, () => game.Z > 1010);
        Until(WalkKeys.S, () => game.Z < 980);
        Assert.Empty(game.Crossed);

        Until(WalkKeys.W, () => game.Z > 1100);
        Assert.Single(game.Crossed);
        Until(WalkKeys.S, () => game.Z < 980);
        Assert.Equal("9 hole (0, 1000), 9 hole (0, 1050)", Sweep.Crossed(game));
    }

    [Fact]
    public void AHoleIsWalkedOverOnlyBesideItsLine()
    {
        var map = new WorldMap(9, "Stair Head", 9002, 1, [new Ground(-300, 0, 300, 1000, 0)], [])
        {
            Holes = [new(new(0, 0, 1000), new(0, 0, 1050))],
        };

        Assert.NotNull(map.GroundAt(WorldMap.HoleReach - 1, 1025, 0, 30));
        Assert.Null(map.GroundAt(WorldMap.HoleReach + 1, 1025, 0, 30));
        Assert.Null(map.GroundAt(0, 1025, 200, 30));
    }

    [Theory]
    [InlineData(WalkKeys.W, true)]
    [InlineData(WalkKeys.A, true)]
    [InlineData(WalkKeys.S, false)]
    public void AnActionSpotNeedsThePlayerToFaceItsLanding(int turn, bool crosses)
    {
        var game = AtTheBreak(0x2b54);
        for (var i = 0; i < 70; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }
        game.Frame([turn], 20);
        game.Frame([WalkKeys.Confirm], 20);

        Assert.Equal(crosses, game.Crossed.Count == 1);
    }

    [Fact]
    public void AnActionSpotWaitsForItsFlag()
    {
        var game = AtTheBreak();
        for (var i = 0; i < 70; i++)
        {
            game.Frame([WalkKeys.W], 20);
        }
        game.Frame([WalkKeys.Confirm], 20);

        Assert.Empty(game.Crossed);
    }

    // On the mod's line the player turns to the next beep and confirms, again on each beep until it has been silent long
    // enough that they are over.
    [Fact]
    public void AtACrossingThePlayerConfirmsOnEachBeepUntilTheBeepHasPaused()
    {
        var beep = new CueCall(ToneChannel.Guidance, new HeldTone(Beacon.AheadHertz, 0, 80), null);
        var seat = new CrossingSeat(beep);

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal(2, seat.Confirms);
    }

    // Says the line, beeps at once twice, then after a long pause beeps on.
    private sealed class CrossingSeat(CueCall beep) : IWalkSeat
    {
        private int heard;

        public int Confirms { get; private set; }

        public long Elapsed { get; private set; }

        public bool Finished => heard > 6;

        public (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear()
        {
            heard++;
            Elapsed += heard == 4 ? FollowTheModPlayer.OverMilliseconds : 0;
            return (heard == 1 ? [Beacon.CrossingText] : [], heard > 1 ? [beep] : []);
        }

        public void Hold(int milliseconds, params int[] keys) => Elapsed += milliseconds;

        public void Press(int key) => Confirms += key == WalkKeys.Confirm ? 1 : 0;

        public void Act(string text)
        {
        }

        public void GiveUp(string why) => heard = 7;
    }

    // #1871 row 3: the mod says "Reached" up to 150 units short of a row's waypoint, and the prompt volume around it is
    // narrower than one step on. One confirm before and one after the step crossed the volume without ever being in it.
    [Fact]
    public void AfterReachedThePlayerConfirmsAsItStepsOnNotOnlyAtTheEnd()
    {
        var seat = new ReachedSeat();

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal(
            ["confirm", .. Enumerable.Range(0, FollowTheModPlayer.StepOnConfirms * 2).Select(at => at % 2 == 0 ? "walk" : "confirm")],
            seat.Steps);
        Assert.Equal(FollowTheModPlayer.StepOnMilliseconds, seat.Walked);
        Assert.InRange(FollowTheModPlayer.StepOnConfirms, 3, int.MaxValue);
    }

    // Says "Reached the objective" at the first listen, then nothing; ends at the next press of the objective key.
    private sealed class ReachedSeat : IWalkSeat
    {
        private int heard;
        private int asked;

        public List<string> Steps { get; } = [];

        public int Walked { get; private set; }

        public long Elapsed { get; private set; }

        public bool Finished => asked > 1;

        public (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear() =>
            (++heard == 2 ? ["Reached the objective"] : [], []);

        public void Hold(int milliseconds, params int[] keys)
        {
            Elapsed += milliseconds;
            if (keys.Length > 0 && asked == 1)
            {
                Steps.Add("walk");
                Walked += milliseconds;
            }
        }

        public void Press(int key)
        {
            if (key == WalkKeys.Confirm)
            {
                Steps.Add("confirm");
            }
            else
            {
                asked++;
            }
        }

        public void Act(string text)
        {
        }

        public void GiveUp(string why) => asked = 2;
    }

    // #2098: the mod says a door is in reach a little before the game's own reach, so one confirm can come too soon.
    [Fact]
    public void ADoorSaidInReachIsTriedAgainAtTheNextBumps()
    {
        var seat = new BumpSeat("Door, in reach", bumps: 7);

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal(1 + FollowTheModPlayer.MaxDoorTries, seat.Pressed.Count(key => key == WalkKeys.Confirm));
    }

    // #2098: map 165's way on is a door the player walked past, then bumped along the wall beyond for the whole walk.
    [Fact]
    public void AsNearAsTheGroundGoesThePlayerHasTheModGuideToTheNearestDoor()
    {
        var seat = new BumpSeat($"{Beacon.NearestText}the objective", bumps: FollowTheModPlayer.MaxEdgeBumps + 2);

        new FollowTheModPlayer().Follow(seat);

        Assert.Equal(1 + FollowTheModPlayer.MaxEdgeBumps, seat.Pressed.Count(key => key == WalkKeys.Confirm));
        Assert.Contains(FieldBindings.Default.CategoryNextKey, seat.Pressed);
        Assert.Contains(FieldBindings.Default.GuideKey, seat.Pressed);
    }

    // Says the line, then bumps at every listen; its nearby list has one door.
    private sealed class BumpSeat(string line, int bumps) : IWalkSeat
    {
        private int heard;

        public List<int> Pressed { get; } = [];

        public long Elapsed { get; private set; }

        public bool Finished => heard > bumps;

        public (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear()
        {
            if (Pressed.Count > 0 && Pressed[^1] == FieldBindings.Default.CategoryNextKey)
            {
                return ([$"{Nearby.CategoryWord(NearbyCategory.DoorsAndExits)}, 1 nearby"], []);
            }
            return heard++ == 0 ? ([line], []) : ([], [new CueCall(ToneChannel.Bump, new HeldTone(90, 0, 80), null)]);
        }

        public void Hold(int milliseconds, params int[] keys) => Elapsed += milliseconds;

        public void Press(int key) => Pressed.Add(key);

        public void Act(string text)
        {
        }

        public void GiveUp(string why) => heard = bumps + 1;
    }

    private static readonly string[] Sonar = ["field", "sonar"];

    // The mod's first-time tips write to the settings file, which must not lose a walk's settings on the way.
    [Fact]
    public void AWalksSettingsOutliveTheModsOwnWrite()
    {
        using var field = VirtualField.Start(TestMaps.Square, Sweep.Settings);

        Assert.True(new SettingsEditor(field.Composed.Context.SettingsStore, field.Composed.Context.Settings)
            .SetAll([new SettingChange(Sonar, "false")]));
        Assert.True(field.Composed.Context.Settings.Current.IsOn(WalkFeature.RouteCrossings));
    }

    // Hands the player one script of lines per listen, then finishes; records on which listen each confirm came.
    private sealed class ScriptedSeat(params string[][] script) : IWalkSeat
    {
        private int heard;

        public List<int> ConfirmedAt { get; } = [];

        public long Elapsed { get; private set; }

        public bool Finished => heard > script.Length;

        public (IReadOnlyList<string> Lines, IReadOnlyList<CueCall> Cues) Hear()
        {
            IReadOnlyList<string> lines = heard < script.Length ? script[heard] : [];
            heard++;
            return (lines, []);
        }

        public void Hold(int milliseconds, params int[] keys) => Elapsed += milliseconds;

        public void Press(int key)
        {
            if (key == WalkKeys.Confirm)
            {
                ConfirmedAt.Add(heard);
            }
        }

        public void Act(string text)
        {
        }

        public void GiveUp(string why) => heard = script.Length + 1;
    }

    [Fact]
    public void WithNoObjectiveThePlayerGivesUpOnTheModsAnswer()
    {
        // The corridor has no objective table: the mod says so, twice, and the player stops.
        using var field = VirtualField.Start(TestMaps.Corridor);
        var session = new WalkSession(field, 20_000);

        new FollowTheModPlayer().Play(session);

        var summary = WalkSummary.Of("corridor", "follow-the-mod", session);
        Assert.False(summary.Reached);
        Assert.Equal(2, summary.ObjectivePresses);
        Assert.Equal($"the player gave up: the mod gave no guidance: \"{ObjectiveGuide.NoObjectiveText}\"", summary.Why);
    }

    [Fact]
    public void TheSummaryCountsEachNoMarkerAnswer()
    {
        // With no goal the walk runs on past the lookout, where the next row has no marker.
        using var field = VirtualField.Start(TestMaps.Tower with { Goal = null });
        var session = new WalkSession(field, 20_000);
        session.Press(FieldBindings.Default.ObjectiveKey);
        session.Hold(4000, WalkKeys.W);

        session.Press(FieldBindings.Default.ObjectiveKey);
        session.Press(FieldBindings.Default.ObjectiveKey);

        var summary = WalkSummary.Of("tower", "by hand", session);
        Assert.Equal(2, summary.NoMarker);
        Assert.Equal(3, summary.ObjectivePresses);
    }

    [Fact]
    public void TheTranscriptHasEveryLineAndCueWithItsTimeAndPlace()
    {
        var report = FieldWalks.Run("tower", new FollowTheModPlayer());

        var transcript = report.Transcript;
        Assert.Equal(transcript.OrderBy(entry => entry.Ms).Select(entry => entry.Ms), transcript.Select(entry => entry.Ms));
        var guiding = Assert.Single(transcript, entry => entry is { Kind: EntryKind.Said, Text: "Guiding to the objective" });
        Assert.Equal((5, 0f), (guiding.Map, guiding.X));
        Assert.Contains(transcript, entry => entry.Kind == EntryKind.Cue && entry.Text.StartsWith("hold Guidance 880 Hz", StringComparison.Ordinal));
        var reached = Assert.Single(transcript, entry => entry is { Kind: EntryKind.Said, Text: "Reached the objective" });
        Assert.Equal(200, reached.Y, 0.01);
    }

    [Fact]
    public void TheReportIsJsonWithTheSummaryAndTranscript()
    {
        var report = FieldWalks.Run("square", new FollowTheModPlayer());

        using var json = JsonDocument.Parse(report.ToJson());

        var summary = json.RootElement.GetProperty("summary");
        Assert.True(summary.GetProperty("reached").GetBoolean());
        Assert.Equal("follow-the-mod", summary.GetProperty("player").GetString());
        Assert.Equal("said", json.RootElement.GetProperty("transcript")[1].GetProperty("kind").GetString());
    }

    [Fact]
    public void FiveSecondsWithNothingSaidOrPlayedIsALongSilence()
    {
        // The tower has no exit for the landmark chime: standing still, nothing sounds.
        using var field = VirtualField.Start(TestMaps.Tower);
        var session = new WalkSession(field, 20_000);

        session.Hold(8000);

        var summary = WalkSummary.Of("tower", "idle", session);
        var silence = Assert.Single(summary.Silences);
        Assert.InRange(silence.ToMs - silence.FromMs, WalkSummary.SilenceMilliseconds, 8000);
        Assert.Equal(8000, silence.ToMs);
    }

    [Fact]
    public void ComingBackToASquareLeftEarlierIsALoop()
    {
        using var field = VirtualField.Start(TestMaps.Corridor);
        var session = new WalkSession(field, 20_000);

        // Up the corridor 1,200 units and back: every square on the way back is a return.
        session.Hold(4000, WalkKeys.W);
        session.Hold(4000, WalkKeys.S);

        var summary = WalkSummary.Of("corridor", "back and forth", session);
        Assert.InRange(summary.Loops, 3, 12);
        Assert.Equal(0, summary.DeadEnds);
    }

    [Fact]
    public void TheModsBackgroundReadsRunBetweenTheWalksFrames()
    {
        using var field = VirtualField.Start(TestMaps.Tower);

        field.Press(FieldBindings.Default.ObjectiveKey);

        // The objective's marker reads, which ran on the thread pool before #1871 and could race the key, ran here.
        Assert.InRange(field.Background.Ran, 1, int.MaxValue);
        Assert.Contains("Guiding to the objective", field.SaidSince(0));
    }

    [Fact]
    public async Task AQueuedTaskWaitsForTheNextFrame()
    {
        var scheduler = new FrameScheduler();
        var task = Task.Factory.StartNew(() => 7, CancellationToken.None, TaskCreationOptions.None, scheduler);

        Assert.False(task.IsCompleted);
        scheduler.RunPending();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.Equal(7, await task);
        Assert.Equal(1, scheduler.Ran);
    }

    [Fact]
    public void TheDevToolPrintsAWalksSummary()
    {
        var (code, output) = WalkCommand.Capture("tower");

        Assert.Equal(0, code);
        Assert.StartsWith("tower, follow-the-mod: reached in ", output);
    }

    [Fact]
    public void TheDevToolSaysWhenAWalkFails()
    {
        var (code, output) = WalkCommand.Capture("corridor", "--player", "route");

        Assert.Equal(1, code);
        Assert.Contains("why: the player gave up: the map has no goal", output);
    }

    [Fact]
    public void TheDevToolListsItsMapsAndRefusesAnUnknownOne()
    {
        Assert.Equal((0, "corridor\nsquare\ntower\nbend\nbend-broken\n"), Normalised(WalkCommand.Capture("list")));
        Assert.Equal(2, WalkCommand.Capture("nowhere").Code);
        Assert.Equal(2, WalkCommand.Capture("tower", "--player", "nobody").Code);
    }

    private static (int, string) Normalised((int Code, string Output) reply) =>
        (reply.Code, reply.Output.ReplaceLineEndings("\n"));
}
