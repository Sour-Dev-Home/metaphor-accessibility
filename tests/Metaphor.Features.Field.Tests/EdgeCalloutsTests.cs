using Metaphor.Core.Input;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The edge callouts (#2215, #2216): drops, the game's own drops and jumps, and stairs said while walking, from
/// made-up edges data. The walker starts at the origin and walks up +z in 100-unit steps; facing +z, +x is on the left
/// (<see cref="CameraFrame"/>).</summary>
[Trait("Category", "Unit")]
public sealed class EdgeCalloutsTests
{
    private readonly NavField field = new();
    private readonly SaidList announcer = new();
    private readonly List<string> logged = [];
    private readonly RecordingRumble rumble = new();
    private bool drops = true;
    private bool stairs = true;
    private bool speaking;
    private long now = 1000;
    private bool usable = true;
    private EdgePlaces places = EdgePlaces.None;

    // A fall ledge across the way at z 400, x -200 to 200, its way out +z.
    private static LedgeLine Across(float z = 400, LedgeBand band = LedgeBand.Fall, float outZ = 1) =>
        new([new(-200, 0, z), new(-100, 0, z), new(0, 0, z), new(100, 0, z), new(200, 0, z)], new(0, outZ), band);

    private EdgeCallouts Callouts() => new(
        field, announcer, () => now, () => drops, () => stairs, _ => Task.FromResult<EdgePlaces?>(places),
        () => speaking, _ => usable, logged.Add, rumble);

    [Theory]
    [InlineData(LedgeBand.Fall, EdgeCalloutScan.DropText)]
    [InlineData(LedgeBand.High, EdgeCalloutScan.HighDropText)]
    [InlineData(LedgeBand.Open, EdgeCalloutScan.EdgeText)]
    public void ALedgeAheadIsSaidOnceByItsBand(LedgeBand band, string text)
    {
        places = new([Across(band: band)], [], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Equal([text], Said());
        Assert.Contains(logged, line => line.Contains("ledge:0", StringComparison.Ordinal));
    }

    [Fact]
    public void ALedgeIsNotSaidAgainOnTheNextStepsUntilThePlayerLeavesIt()
    {
        places = new([Across()], [], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);
        // Back down the way, past the leave distance, and up again: a new approach.
        Walk(callouts, 2, 1, 0, -1, -2, -3, -4);
        Walk(callouts, -3, -2, -1, 0, 1, 2);

        Assert.Equal([EdgeCalloutScan.DropText, EdgeCalloutScan.DropText], Said());
    }

    [Fact]
    public void ALedgeBehindOrWalkedAwayFromIsNotSaid()
    {
        // Behind: a ledge at z -200 facing -z, walked away from; beside: one at z 400 whose way out is across the walk.
        places = new([Across(z: -200, outZ: -1), new([new(250, 0, 200), new(250, 0, 300)], new(1, 0))],
            [new(new(0, 0, -150), new(0, 100, -600), new(0, -1))], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void ACrossingStairsEndOrLedgePointBehindOrFarOffTheWayIsNotSaid()
    {
        // Each passes every other test: a jump spot behind; a stairs bottom behind whose way up is across the walk; a
        // ledge walked toward, from its inside, but 59 degrees and more off the way.
        places = new([new([new(250, 0, 250)], new(0, 1))],
            [new(new(0, 0, -150), new(300, 100, -150), new(1, 0))],
            [new(new(0, 0, -150), new(0, -300, -400), 100, null, CrossingKind.JumpDown)]);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2);

        Assert.Empty(Said());
    }

    [Fact]
    public void TurningAsideAtTheTopOfStairsJustClimbedSaysNothing()
    {
        places = new([], [new(new(0, 0, 250), new(0, 100, 600), new(0, 1))], []);
        var callouts = Callouts();

        // Up the stairs' west side, 200 off their middle, to past the top, then across the landing toward the middle,
        // where the top lies ahead-left: no "Stairs down" for stairs just climbed.
        foreach (var at in new (float X, float Z)[] { (-200, 0), (-200, 100), (-200, 200), (-200, 300), (-200, 400),
            (-200, 500), (-200, 600), (-200, 700), (-100, 700) })
        {
            field.Pose = new(at.X, 0, at.Z, 0, CameraHeading: 0);
            callouts.Keys([]);
        }

        Assert.Equal(["Stairs up on the left"], Said());
    }

    [Fact]
    public void ALongLedgeAtAJumpDownIsNotSaidAgainAsTheJump()
    {
        // The jump at the ledge's east end: the west points lie beyond its reach and are a drop, said first as the
        // nearest; the jump, sharing the ledge's key, is not said after it on the same approach.
        places = new([new([new(-200, 0, 400), new(-100, 0, 400), new(0, 0, 400), new(100, 0, 400), new(200, 0, 400),
                new(300, 0, 400)], new(0, 1))],
            [], [new(new(250, 0, 400), new(250, -300, 600), 100, null, CrossingKind.JumpDown)]);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Equal([EdgeCalloutScan.DropText], Said());
    }

    // #2450: with clock hours on, the stairs' side is an hour on the right, not "on the right".
    [Fact]
    public void WithClockHoursStairsOnTheRightSayTheirHour()
    {
        places = new([], [new(new(-200, 0, 250), new(-200, 100, 600), new(0, 1))], []);

        var callouts = new EdgeCallouts(
            field, announcer, () => now, () => drops, () => stairs, _ => Task.FromResult<EdgePlaces?>(places),
            () => speaking, _ => usable, logged.Add, rumble)
        {
            ClockHours = () => true,
        };

        Walk(callouts, 0, 1, 2, 3, 4, 5);

        Assert.Matches("^Stairs up at [1-5] o'clock$", Assert.Single(Said()));
    }

    [Fact]
    public void StairsOnTheRightAreSaidAsStairsUpOnTheRight()
    {
        // Facing +z, -x is on the right.
        places = new([], [new(new(-200, 0, 250), new(-200, 100, 600), new(0, 1))], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3, 4, 5);

        Assert.Equal(["Stairs up on the right"], Said());
    }

    [Fact]
    public void WalkingUpTheStairsSaysNeitherEndAgainAndTheTopIsSaidFromAbove()
    {
        // Straight ahead, walked up from the bottom to past the top, then back toward the top from past it.
        places = new([], [new(new(0, 0, 250), new(0, 100, 600), new(0, 1))], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14);
        Walk(callouts, 13, 12, 11, 10, 9, 8, 7);

        Assert.Equal(["Stairs up ahead", "Stairs down ahead"], Said());
    }

    [Fact]
    public void AStoryDropIsSaidAsAWayToTakeAndItsLedgeIsNotADanger()
    {
        // The game's jump down at the ledge's middle (#2054): every ledge point lies within its reach.
        places = new([Across()], [], [new(new(0, 0, 400), new(0, -300, 600), 100, null, CrossingKind.JumpDown)]);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Equal(["Jump down ahead"], Said());
    }

    [Fact]
    public void AStoryDropWaitingForAFlagNotSetIsADrop()
    {
        places = new([Across()], [], [new(new(0, 0, 400), new(0, -300, 600), 100, 77, CrossingKind.JumpDown)]);
        usable = false;
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Equal([EdgeCalloutScan.DropText], Said());
    }

    [Fact]
    public void AJumpAcrossOnTheLeftNamesItsSide()
    {
        places = new([], [], [new(new(220, 0, 250), new(800, 0, 250), 100, null, CrossingKind.DashJump)]);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2);

        Assert.Equal(["Jump across on the left"], Said());
    }

    // #2387: a jump the game starts on entry is named as one, so a player knows walking in sets it off.
    [Fact]
    public void AJumpOnEntrySaysSo()
    {
        places = new([], [], [new(new(220, 0, 250), new(800, 0, 250), 100, null, CrossingKind.AutoJump)]);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2);

        Assert.Equal(["Jump on entry on the left"], Said());
    }

    [Fact]
    public void EachSettingTellsOnlyItsOwnAndNothingWhileSpeakingOrOutOfFreeRoam()
    {
        places = new([Across()], [new(new(-200, 0, 250), new(-200, 100, 600), new(0, 1))], []);
        drops = false;
        var callouts = Callouts();
        Walk(callouts, 0, 1, 2, 3);
        Assert.Equal(["Stairs up on the right"], Said());

        announcer.Said.Clear();
        drops = true;
        stairs = false;
        var quiet = Callouts();
        speaking = true;
        Walk(quiet, 0, 1, 2);
        field.Roaming = false;
        Walk(quiet, 3);
        Assert.Empty(Said());

        // Once quiet and back in free roam the drop still waits to be said.
        speaking = false;
        field.Roaming = true;
        Walk(quiet, 0, 1, 2);
        Assert.Equal([EdgeCalloutScan.DropText], Said());
    }

    [Fact]
    public void ALedgeOnAnotherFloorIsNotSaid()
    {
        places = new([new([new(0, 400, 400), new(100, 400, 400)], new(0, 1))], [], []);
        var callouts = Callouts();

        Walk(callouts, 0, 1, 2, 3);

        Assert.Empty(Said());
    }

    [Fact]
    public async Task TheLoaderKeepsTheLastMapAndHasNoneForAMapWithNoFile()
    {
        var named = 0;
        var load = EdgeCallouts.Loader(map => { named++; return map == 1 ? (150, 6) : null; }, read => Task.FromResult(read()));

        Assert.NotEmpty((await load(1))!.Stairs);
        Assert.Same(load(1), load(1));
        Assert.Null(await load(2));
        Assert.Equal(2, named);
    }

    [Theory]
    [InlineData(LedgeBand.Fall)]
    [InlineData(LedgeBand.High)]
    [InlineData(LedgeBand.Open)]
    public void ADropSaidPulsesItsBandsPatternOnceAtTheSameMoment(LedgeBand band)
    {
        places = new([Across(band: band)], [], []);
        var callouts = Callouts();

        // Said on the first step, to z 100, at the reach, 300 short of the ledge across the way (#2288); the pulse is the
        // band's own, as literals.
        Walk(callouts, 0, 1);
        Assert.Single(Said());
        var played = Assert.Single(rumble.Played);
        Walk(callouts, 2, 3);

        Assert.Single(rumble.Played);
        Assert.Equal(band switch
        {
            LedgeBand.High => (ushort)0x7000,
            LedgeBand.Open => (ushort)0,
            _ => (ushort)0x5000,
        }, played.Steps[0].Low);
        Assert.Equal(band == LedgeBand.Open ? (ushort)0x5000 : (ushort)0, played.Steps[0].High);
        Assert.Equal(band == LedgeBand.High ? 3 : 1, played.Steps.Count);
    }

    [Fact]
    public void NoRumbleWithoutWordsOrForAWayToTake()
    {
        // The game's own jump down is said, as a way to take, with no rumble; a drop held back while speaking pulses
        // nothing either (#2288: alongside sound, never instead).
        places = new([Across()], [], [new(new(0, 0, 400), new(0, -300, 600), 100, null, CrossingKind.JumpDown)]);
        Walk(Callouts(), 0, 1, 2, 3);
        places = new([Across()], [], []);
        speaking = true;
        Walk(Callouts(), 0, 1, 2, 3);

        Assert.Equal(["Jump down ahead"], Said());
        Assert.Empty(rumble.Played);
    }

    private static List<RumbleStep> Steps(RumblePattern pattern) => [.. pattern.Steps];

    private sealed class RecordingRumble : IPadRumble
    {
        public List<RumblePattern> Played { get; } = [];

        public void Play(RumblePattern pattern) => Played.Add(pattern);
    }

    private void Walk(EdgeCallouts callouts, params int[] steps)
    {
        foreach (var step in steps)
        {
            now += 500;
            field.Pose = new(0, 0, step * 100, 0, CameraHeading: 0);
            callouts.Keys([]);
        }
    }

    private List<string> Said() => [.. announcer.Said.Select(a => a.Text)];
}
