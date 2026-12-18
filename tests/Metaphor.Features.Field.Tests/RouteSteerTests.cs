using System.Numerics;

namespace Metaphor.Features.Field.Tests;

/// <summary>The route steering's own rules (#2143): a hairpin is walked to its corner, a side-step goes the way its log
/// line says, and a beep that points away for a moment keeps a recovery going. Bearings are left positive: with the
/// camera looking along +z, +x is on the left (<see cref="CameraFrame.Bearing"/>).</summary>
[Trait("Category", "Unit")]
public sealed class RouteSteerTests
{
    private readonly RouteSteer steer = new();

    private static FieldPose At(float x, float z, double camera = 0) => new(x, 0, z, 0, CameraHeading: camera);

    [Fact]
    public void OnAHairpinStillComingInItWalksToTheCornerNotAcrossToTheNextLeg()
    {
        // Walking up +z to a corner at (0, 0), the next leg doubling back down to (60, -400).
        IReadOnlyList<Vector3> corners = [new(0, 0, 0), new(60, 0, -400)];
        steer.Step(At(0, -500), corners, 0, 0);

        var step = steer.Step(At(0, -90), corners, 0, 50);

        Assert.True(step.Following);
        Assert.InRange(step.Bearing, -0.1, 0.1);
    }

    [Fact]
    public void ItTurnsAtACornerTheBeepHasAlreadyMovedOnFrom()
    {
        // The beep moves on 100 units early (RouteFollower.AdvanceRadius): the walk still heads for the corner first.
        steer.Step(At(0, -300), [new(0, 0, 0), new(400, 0, 0)], 0, 0);
        var next = CameraFrame.Bearing(At(0, -90), 400, 0);

        var step = steer.Step(At(0, -90), [new(400, 0, 0)], next, 50);

        Assert.True(step.Following);
        Assert.InRange(step.Bearing, -0.1, 0.1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.0)]
    public void AStuckWalkBacksOffThenStepsLeftThenRightOnItsNextTry(double camera)
    {
        // Heading along +z toward (0, 1000), the player never moving.
        IReadOnlyList<Vector3> corners = [new(0, 0, 1000)];
        var pose = At(0, 0, camera);
        var beep = CameraFrame.Bearing(pose, 0, 1000);
        var now = 0L;
        SteerStep Step(long at) => steer.Step(pose, corners, beep, now = at);

        Step(0);
        var backing = Step(RouteSteer.StuckMilliseconds);
        var left = Step(now + RouteSteer.BackOffMilliseconds);
        var planned = Step(now + RouteSteer.SideStepMilliseconds);
        Step(now + 1);
        Step(now + RouteSteer.StuckMilliseconds);
        var right = Step(now + RouteSteer.BackOffMilliseconds);

        Assert.Equal(CameraFrame.Normalised(beep + Math.PI), backing.Bearing, 3);
        Assert.Contains("side-stepping left", backing.Note, StringComparison.Ordinal);
        // Left of +z is +x.
        Assert.Equal(CameraFrame.Bearing(pose, 100, 0), left.Bearing, 3);
        Assert.Equal(new Vector3(0, 0, (float)AutoWalk.AvoidAheadUnits), planned.Avoid!.Value);
        Assert.Equal(CameraFrame.Bearing(pose, -100, 0), right.Bearing, 3);
    }

    [Fact]
    public void ABeepPointingAwayForAMomentKeepsTheRecoveryGoing()
    {
        IReadOnlyList<Vector3> corners = [new(0, 0, 1000)];
        var pose = At(0, 0);
        steer.Step(pose, corners, 0, 0);
        Assert.NotNull(steer.Step(pose, corners, 0, RouteSteer.StuckMilliseconds).Note);

        // The beep's bearing is from its last poll: a moment's disagreement hands no step back mid-recovery.
        var during = steer.Step(pose, corners, Math.PI, RouteSteer.StuckMilliseconds + 100);

        Assert.True(during.Following);
        Assert.Equal(Math.PI, Math.Abs(during.Bearing), 3);
    }

    [Fact]
    public void ABeepPointingAwayForLongerHandsBackToTheBeep()
    {
        IReadOnlyList<Vector3> corners = [new(0, 0, 1000)];
        var pose = At(0, 0);
        steer.Step(pose, corners, 0, 0);

        Assert.False(steer.Step(pose, corners, Math.PI, 100).Following);
        Assert.False(steer.Step(pose, corners, Math.PI, 100 + RouteSteer.DisagreeMilliseconds).Following);
        // Agreeing again, it starts its stuck count afresh rather than recovering at once.
        Assert.Null(steer.Step(pose, corners, 0, RouteSteer.StuckMilliseconds + 100).Note);
    }
}
