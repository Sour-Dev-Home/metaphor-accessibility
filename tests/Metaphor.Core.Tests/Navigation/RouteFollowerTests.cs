using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Following a planned route (#690): aiming at the next corner, moving on near it, and asking for a new route
/// off the path, when stuck, or after a plan found none. Made-up routes in game units.</summary>
[Trait("Category", "Unit")]
public sealed class RouteFollowerTests
{
    private static readonly Vector3 Start = new(0, 0, 0);

    // East 1000, then north 1000 to the target.
    private static readonly RoutePlan LShape =
        new(RouteOutcome.Found, [new(1000, 0, 0), new(1000, 0, 1000)], "");

    private readonly RouteFollower follower = new();

    private RouteFollower Following(long now = 0)
    {
        Assert.Equal("start", follower.Step(Start, now).Replan);
        follower.Accept(LShape, Start, now);
        return follower;
    }

    [Fact]
    public void ItAimsAtTheFirstCorner()
    {
        var step = Following().Step(new(100, 0, 0), 100);

        Assert.Equal(new Vector3(1000, 0, 0), step.Aim);
        Assert.Null(step.Replan);
    }

    [Fact]
    public void ItMovesOnWithinTheRadiusButNotPastTheTarget()
    {
        Following();

        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(950, 0, 30), 1000).Aim);
        Assert.Equal(1, follower.Corner);
        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(1000, 0, 990), 2000).Aim);
        Assert.Equal(1, follower.Corner);
    }

    [Fact]
    public void LeavingThePathAsksOnceForANewRoute()
    {
        Following();

        Assert.Equal("off path", follower.Step(new(500, 0, -400), 100).Replan);
        Assert.Null(follower.Step(new(500, 0, -400), 200).Replan);
        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(500, 0, -400), 200).Aim);

        follower.Accept(LShape, new(500, 0, -400), 300);

        Assert.Null(follower.Step(new(500, 0, -400), 400).Replan);
    }

    [Fact]
    public void NoProgressAsksForANewRoute()
    {
        Following();
        follower.Step(new(200, 0, 0), 0);

        Assert.Null(follower.Step(new(210, 0, 0), RouteFollower.StuckMilliseconds - 1).Replan);
        Assert.Equal("stuck", follower.Step(new(210, 0, 0), RouteFollower.StuckMilliseconds).Replan);
    }

    [Fact]
    public void ProgressKeepsTheRoute()
    {
        Following();

        for (var t = 0; t <= 4 * RouteFollower.StuckMilliseconds; t += 500)
        {
            Assert.Null(follower.Step(new(t / 20f, 0, 0), t).Replan);
        }
    }

    [Fact]
    public void WithNoRouteItGuidesStraightAndRetriesLater()
    {
        Assert.Equal("start", follower.Step(Start, 0).Replan);
        Assert.Null(follower.Step(Start, 10).Replan);

        follower.Accept(RoutePlan.Failed(RouteOutcome.NoPath, ""), Start, 100);

        Assert.Null(follower.Step(Start, 100 + RouteFollower.RetryMilliseconds - 1).Aim);
        Assert.Null(follower.Step(Start, 100 + RouteFollower.RetryMilliseconds - 1).Replan);
        Assert.Equal("retry", follower.Step(Start, 100 + RouteFollower.RetryMilliseconds).Replan);
    }

    // #2021: a plan with no path to the target may still lead part of the way; it is followed as a route is.
    [Fact]
    public void ALeadOfAPlanWithNoPathIsFollowed()
    {
        var corner = Start + new Vector3(0, 0, 1000);
        follower.Step(Start, 0);
        follower.Accept(new RoutePlan(RouteOutcome.NoPath, [corner, new(5000, 0, 5000)], ""), Start, 0);

        Assert.Equal(corner, follower.Step(Start, 100).Aim);
    }

    // Past the lead's end the way is straight on over what the files don't show, so it asks again as with no route: the
    // player may have reached the next area.
    [Fact]
    public void PastALeadsEndItRetries()
    {
        follower.Step(Start, 0);
        follower.Accept(new RoutePlan(RouteOutcome.NoPath, [new(0, 0, 1000), new(0, 0, 5000)], ""), Start, 0);

        Assert.Null(follower.Step(new(0, 0, 500), RouteFollower.RetryMilliseconds).Replan);
        Assert.Equal("retry", follower.Step(new(0, 0, 1000), RouteFollower.RetryMilliseconds + 100).Replan);
    }

    [Fact]
    public void WhileTheNavMeshLoadsItRetriesSooner()
    {
        follower.Step(Start, 0);
        follower.Accept(RoutePlan.Failed(RouteOutcome.Loading, ""), Start, 0);

        Assert.Equal("retry", follower.Step(Start, RouteFollower.LoadingRetryMilliseconds).Replan);
    }

    [Fact]
    public void ResetForgetsTheRoute()
    {
        Following();
        follower.Reset();

        Assert.False(follower.HasRoute);
        Assert.Equal("start", follower.Step(Start, 0).Replan);
    }

    // #2054: north 1000 to a spot 300 across, over a break of 600 to the landing, then on to the target.
    private static readonly Vector3 Spot = new(0, 0, 1000);
    private static readonly Vector3 Landing = new(0, 0, 1600);
    private static readonly RoutePlan OverABreak =
        new(RouteOutcome.Found, [Spot, Landing, new(0, 0, 3000)], "") { Crossings = [new(0, 150)] };

    private void Cross()
    {
        follower.Step(Start, 0);
        follower.Accept(OverABreak, Start, 0);
    }

    [Fact]
    public void AtACrossingItAimsAtTheLandingAndWaitsAsLongAsThePlayerDoes()
    {
        Cross();

        Assert.Equal(new RouteStep(Spot, null), follower.Step(new(0, 0, 840), 100));
        for (var now = 200L; now < 20 * RouteFollower.StuckMilliseconds; now += 500)
        {
            Assert.Equal(new RouteStep(new(0, 0, 1560), null, Spot, CrossingKind.DashJump), follower.Step(new(0, 0, 960), now));
        }
        Assert.True(follower.CrossingAhead);
    }

    // A short jump's landing can be beside or behind a player at the edge of its spot: the way to face is the spot's own.
    [Fact]
    public void AtACrossingTheWayToFaceIsTheSpotsWhereverThePlayerStandsInIt()
    {
        Cross();

        Assert.Equal(new Vector3(100, 0, 1660), follower.Step(new(100, 0, 1060), 100).Aim);
    }

    // No new route from mid-air, and the next corner only once the player is over.
    [Fact]
    public void OverACrossingItGoesOnOnlyFromTheLanding()
    {
        Cross();
        follower.Step(new(0, 0, 1000), 100);

        Assert.Equal(new RouteStep(Landing, null), follower.Step(new(0, 80, 1300), 400));
        Assert.True(follower.CrossingAhead);
        Assert.Equal(new RouteStep(new(0, 0, 3000), null), follower.Step(new(0, 0, 1590), 900));
        Assert.False(follower.CrossingAhead);
        Assert.Null(follower.Step(new(0, 0, 1700), 1200).Replan);
    }

    [Fact]
    public void WalkingAwayFromACrossingAsksForANewRoute()
    {
        Cross();
        follower.Step(new(0, 0, 1000), 100);

        Assert.Equal("off path", follower.Step(new(600, 0, 1000), 2000).Replan);
    }

    // A floor below the spot isn't in it.
    [Fact]
    public void UnderACrossingIsNotAtIt()
    {
        Cross();

        Assert.Null(follower.Step(new(0, -400, 1000), 100).Crossing);
    }
}
