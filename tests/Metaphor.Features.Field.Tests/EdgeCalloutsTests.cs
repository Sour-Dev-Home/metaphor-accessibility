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
        () => speaking, _ => usable, logged.Add);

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
