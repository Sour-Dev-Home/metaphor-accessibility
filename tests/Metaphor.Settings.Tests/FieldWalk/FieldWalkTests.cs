using Metaphor.Core.Cues;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk's known answers (#1871): the whole mod, composed as in the game, walked over tiny
/// hand-built maps (<see cref="TestMaps"/>) by a fake game, and what it says and plays checked against what each map
/// was built to give.</summary>
[Trait("Category", "Unit")]
public sealed class FieldWalkTests
{
    // The movement keys and the game's confirm (VK_* in WinUser.h).
    private const int W = 0x57;
    private const int A = 0x41;
    private const int D = 0x44;
    private const int Confirm = 0x0D;

    private static readonly FieldBindings Keys = FieldBindings.Default;

    [Fact]
    public void WalkingUpTheCorridorMovesThePlayerWithNoBump()
    {
        using var walk = VirtualField.Start(TestMaps.Corridor);

        walk.Hold(1000, W);

        Assert.InRange(walk.Game.Z, 350, 450);
        Assert.Equal(0, walk.Game.X, 0.01);
        Assert.Empty(walk.Cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void WalkingIntoTheCorridorsSideWallStopsThePlayerAndThuds()
    {
        using var walk = VirtualField.Start(TestMaps.Corridor);

        walk.Hold(1000, D);
        var stopped = walk.Game.X;
        walk.Hold(500, D);

        Assert.InRange(stopped, -100, -90);
        Assert.Equal(stopped, walk.Game.X);
        Assert.NotEmpty(walk.Cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void TheNearbyListNamesTheCorridorsExitAhead()
    {
        using var walk = VirtualField.Start(TestMaps.Corridor);
        var from = walk.Said.Count;

        walk.Press(Keys.NearbyKey);

        Assert.Contains("1 nearby. East Road, 19 steps north", walk.SaidSince(from));
    }

    [Fact]
    public void TheCorridorsExitChimesAsALandmarkFromStraightAhead()
    {
        using var walk = VirtualField.Start(TestMaps.Corridor);

        walk.Wait(1500);

        var chime = Assert.Single(walk.Cues.Held(ToneChannel.Landmark));
        Assert.Equal(0, chime.Pan, 0.01);
    }

    [Fact]
    public void WalkingOntoTheExitLeadsToTheRoadWhereAmINames()
    {
        using var walk = VirtualField.Start(TestMaps.Corridor);

        walk.Hold(7000, W);
        walk.Wait(FakeFieldGame.MapChangeMilliseconds);
        var from = walk.Said.Count;
        walk.Press(Keys.PlaceKey);

        Assert.Equal(2, walk.Game.Map.Id);
        Assert.Contains("East Road", walk.SaidSince(from));
    }

    [Fact]
    public void TheNearbyListNamesTheDoorByWhereItLeadsAndTheExaminePointByItsName()
    {
        using var walk = VirtualField.Start(TestMaps.Square);
        var from = walk.Said.Count;

        walk.Press(Keys.NearbyKey);

        Assert.Contains("2 nearby. Notice Board, 3 steps west. Door to Wayfarer Inn, 4 steps north", walk.SaidSince(from));
    }

    [Fact]
    public void ConfirmingAtTheDoorEntersTheInnWhereAmINames()
    {
        using var walk = VirtualField.Start(TestMaps.Square);

        walk.Hold(1000, W);
        walk.Press(Confirm);
        walk.Wait(FakeFieldGame.MapChangeMilliseconds);
        var from = walk.Said.Count;
        walk.Press(Keys.PlaceKey);

        Assert.Equal(4, walk.Game.Map.Id);
        Assert.Contains("Wayfarer Inn", walk.SaidSince(from));
    }

    [Fact]
    public void ConfirmingOutOfTheDoorsReachLeavesThePlayerInTheSquare()
    {
        using var walk = VirtualField.Start(TestMaps.Square);

        walk.Hold(500, A);
        walk.Press(Confirm);

        Assert.Equal(3, walk.Game.Map.Id);
    }

    [Fact]
    public void TheObjectiveKeyGuidesUpTheStairsAndReachingTheLookoutEndsTheRow()
    {
        using var walk = VirtualField.Start(TestMaps.Tower);
        var from = walk.Said.Count;
        var cues = walk.Cues.Count;

        walk.Press(Keys.ObjectiveKey);
        walk.Wait(500);

        Assert.Contains("Guiding to the objective", walk.SaidSince(from));
        var beep = Assert.Single(walk.Cues.HeldSince(cues, ToneChannel.Guidance).Take(1));
        Assert.Equal(0, beep.Pan, 0.05);

        walk.Hold(4000, W);

        Assert.Equal(200, walk.Game.Y, 0.01);
        Assert.Contains("Reached the objective", walk.SaidSince(from));
        Assert.True(walk.Game.Has(TestMaps.SpeakToTheWarden));

        // The next row has no waypoint here, and the map no marker.
        from = walk.Said.Count;
        walk.Press(Keys.ObjectiveKey);

        Assert.Equal(["No marker here; explore to continue"], walk.SaidSince(from));
    }

    [Fact]
    public void ClimbingTheStairsIsNoBump()
    {
        using var walk = VirtualField.Start(TestMaps.Tower);

        walk.Hold(2700, W);

        Assert.InRange(walk.Game.Z, 800, 1000);
        Assert.Equal(200, walk.Game.Y, 0.01);
        Assert.Empty(walk.Cues.Held(ToneChannel.Bump));
    }
}
