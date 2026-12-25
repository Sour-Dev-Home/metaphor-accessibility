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

    // #2457: the aim is the farthest corner a straight walk reaches. Open ground: every straight walk holds.
    private static bool Open(Vector3 from, Vector3 to) => true;

    // The L's inside corner is a wall: north is open only from x 800 on, a made-up wall at x < 800 north of z 100.
    private static bool AroundTheL(Vector3 from, Vector3 to) => to.Z <= 100 || (from.X >= 800 && to.X >= 800);

    [Fact]
    public void InOpenGroundTheAimIsTheTargetFromTheStart()
    {
        var step = Following().Step(new(100, 0, 0), 100, Open);

        Assert.Equal(new Vector3(1000, 0, 1000), step.Aim);
        Assert.Null(step.Replan);
    }

    [Fact]
    public void RoundABendTheAimIsTheBendUntilItIsPassed()
    {
        Following();

        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(100, 0, 0), 100, AroundTheL).Aim);
        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(600, 0, 0), 600, AroundTheL).Aim);
        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(850, 0, 0), 900, AroundTheL).Aim);
    }

    [Fact]
    public void OffTheRouteButClosingInOnWalkableGroundAsksForNoNewRoute()
    {
        Following();

        // The player's own line to the target, 700 units off the route's first leg, closing in all the way.
        for (var t = 1; t <= 9; t++)
        {
            var step = follower.Step(new(t * 100, 0, t * 100), t * 200, Open);
            Assert.Null(step.Replan);
            Assert.Equal(new Vector3(1000, 0, 1000), step.Aim);
        }
    }

    [Fact]
    public void AWalkOffEveryLegStillClosingInAsksForNoNewRoute()
    {
        Following();

        // Up the left side first: 400 units off the line from the start to the target, yet closer to it each step.
        for (var t = 1; t <= 6; t++)
        {
            Assert.Null(follower.Step(new(0, 0, t * 100), t * 200, Open).Replan);
        }
    }

    [Fact]
    public void AStraightWalkThatStopsReachingAnyCornerAsksForANewRouteOnce()
    {
        var clear = true;
        Following();
        Assert.Null(follower.Step(new(100, 0, 100), 100, (_, _) => clear).Replan);

        clear = false;

        // Standing where the walk stopped reaching it: no longer closing in.
        Assert.Null(follower.Step(new(150, 0, 150), 200, (_, _) => clear).Replan);
        Assert.Null(follower.Step(new(150, 0, 150), 200 + RouteFollower.BlockedMilliseconds - 1, (_, _) => clear).Replan);
        Assert.Equal("blocked", follower.Step(new(150, 0, 150), 200 + RouteFollower.BlockedMilliseconds, (_, _) => clear).Replan);

        // The new route is walked corner by corner from there: a walk the cells allow and the game doesn't never loops.
        clear = true;
        follower.Accept(LShape, new(150, 0, 150), 1300);
        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(160, 0, 150), 1400, (_, _) => clear).Aim);
        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(400, 0, 150), 1500, (_, _) => clear).Aim);
    }

    [Fact]
    public void AStraightWalkThatStopsReachingWhileClosingInAsksForNoNewRoute()
    {
        var clear = true;
        Following();
        follower.Step(new(100, 0, 100), 100, (_, _) => clear);
        clear = false;

        for (var t = 1; t <= 10; t++)
        {
            Assert.Null(follower.Step(new(100 + (t * 30), 0, 100 + (t * 30)), 100 + (t * 400), (_, _) => clear).Replan);
        }
    }

    [Fact]
    public void AWalkThatFlickersClearAgainAsksForNoNewRoute()
    {
        var clear = true;
        Following();
        follower.Step(new(100, 0, 100), 100, (_, _) => clear);
        for (var t = 1; t <= 10; t++)
        {
            clear = t % 2 == 0;
            Assert.Null(follower.Step(new(100 + (t * 20), 0, 100 + (t * 20)), 100 + (t * 400), (_, _) => clear).Replan);
        }
    }

    [Fact]
    public void AStraightWalkNeverLooksPastAStepTheCellsLeaveOut()
    {
        // Stairs the cells leave out: 300 up over 100 across, between the first corner and the next.
        follower.Step(Start, 0);
        follower.Accept(new(RouteOutcome.Found, [new(500, 0, 0), new(600, 300, 0), new(1000, 300, 0)], ""), Start, 0);

        Assert.Equal(new Vector3(500, 0, 0), follower.Step(new(100, 0, 0), 100, Open).Aim);
    }

    [Fact]
    public void OffTheRouteAndNoLongerClosingInAsksForANewRoute()
    {
        Following();
        follower.Step(new(300, 0, 300), 100, Open);

        Assert.Null(follower.Step(new(300, 0, 300), 100 + RouteFollower.StuckMilliseconds - 1, Open).Replan);
        Assert.Equal("stuck", follower.Step(new(300, 0, 300), 100 + RouteFollower.StuckMilliseconds, Open).Replan);
    }

    [Fact]
    public void WithNoCornerInAStraightWalkTheRouteIsFollowedAsBefore()
    {
        // A ledge between the player and every corner: the margin keeps the walk off it, so the aim stays on the route.
        Following();

        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(100, 0, 0), 100, (_, _) => false).Aim);
        Assert.Equal("off path", follower.Step(new(500, 0, -400), 200, (_, _) => false).Replan);
    }

    [Fact]
    public void AStraightWalkNeverAimsPastALeadsEnd()
    {
        // #2021: the target past the lead is asked for again only once the player is at the lead's end.
        var corner = Start + new Vector3(0, 0, 1000);
        follower.Step(Start, 0);
        follower.Accept(new RoutePlan(RouteOutcome.NoPath, [corner, new(5000, 0, 5000)], ""), Start, 0);

        Assert.Equal(corner, follower.Step(Start, 100, Open).Aim);
        Assert.Null(follower.Step(new(0, 0, 700), RouteFollower.RetryMilliseconds + 100, Open).Replan);
    }

    [Fact]
    public void AfterAStuckRouteTheNextIsWalkedCornerByCornerUntilThePlayerMovesOn()
    {
        Following();
        follower.Step(new(100, 0, 100), 0, Open);
        Assert.Equal("stuck", follower.Step(new(100, 0, 100), RouteFollower.StuckMilliseconds, Open).Replan);
        var at = RouteFollower.StuckMilliseconds + 100;
        follower.Accept(LShape, new(100, 0, 100), at);

        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(150, 0, 100), at + 100, Open).Aim);
        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(300, 0, 100), at + 200, Open).Aim);
    }

    [Fact]
    public void AfterAStuckRouteACornerNoStraightWalkGoesOnFromIsHeldUntilReached()
    {
        // North of z 100 is walled off from everywhere: no straight walk reaches the L's end.
        static bool Walled(Vector3 from, Vector3 to) => to.Z <= 100;
        Following();
        follower.Step(new(900, 0, 100), 0, Walled);
        Assert.Equal("stuck", follower.Step(new(900, 0, 100), RouteFollower.StuckMilliseconds, Walled).Replan);
        var at = RouteFollower.StuckMilliseconds + 100;
        follower.Accept(LShape, new(900, 0, 100), at);

        // 80 from the bend: inside AdvanceRadius, outside HeldRadius.
        Assert.Equal(new Vector3(1000, 0, 0), follower.Step(new(930, 0, 40), at + 100, Walled).Aim);
        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(970, 0, 20), at + 200, Walled).Aim);
    }

    [Fact]
    public void AfterAStuckRouteACornerAStraightWalkGoesOnFromIsPassedAtAdvanceRadius()
    {
        // The bend itself is walled from the stuck spot, so that route is stuck; the L's end is in a walk from x 900 on.
        static bool PastTheBend(Vector3 from, Vector3 to) => to.Z > 100 && from.X >= 920;
        Following();
        follower.Step(new(900, 0, 100), 0, PastTheBend);
        Assert.Equal("stuck", follower.Step(new(900, 0, 100), RouteFollower.StuckMilliseconds, PastTheBend).Replan);
        var at = RouteFollower.StuckMilliseconds + 100;
        follower.Accept(LShape, new(900, 0, 100), at);

        Assert.Equal(new Vector3(1000, 0, 1000), follower.Step(new(930, 0, 40), at + 100, PastTheBend).Aim);
    }

    [Fact]
    public void AStraightWalkNeverAimsPastACrossingsSpot()
    {
        Cross();

        Assert.Equal(Spot, follower.Step(new(0, 0, 200), 100, Open).Aim);
    }

    // #2498: off the cells the aim is kept, 200 off the leg, while the player comes nearer the target (1000, 1000).
    private RouteStep Off(float x, float z, long now, Footing under) => follower.Step(new(x, 0, z), now, under: _ => under);

    [Fact]
    public void OnLeftOutGroundItPlansOnceAndKeepsTheAimWhileThePlayerNearsTheTarget()
    {
        Following();
        Assert.Equal("off path", Off(300, 200, 100, Footing.LeftOut).Replan);
        follower.Accept(LShape, Start, 150);

        for (var i = 1; i <= 25; i++)
        {
            Assert.Null(Off(300 + (10 * i), 200 + (10 * i), 100 + (100 * i), Footing.LeftOut).Replan);
        }
        // Out beside a cell, which may be a wall's border.
        Assert.Equal("off path", Off(560, 460, 2700, Footing.Border).Replan);
    }

    [Fact]
    public void OnLeftOutGroundWithNoProgressTheAimIsNotKept()
    {
        Following();
        Off(300, 200, 100, Footing.LeftOut);
        follower.Accept(LShape, Start, 150);

        Assert.Null(Off(300, 200, 100 + RouteFollower.LeftOutMilliseconds - 1, Footing.LeftOut).Replan);
        Assert.Equal("off path", Off(300, 200, 100 + RouteFollower.LeftOutMilliseconds, Footing.LeftOut).Replan);
    }

    [Fact]
    public void OnLeftOutGroundTheStuckRuleHolds()
    {
        Following();
        Off(990, 200, 100, Footing.LeftOut);
        follower.Accept(new(RouteOutcome.Found, [new(0, 0, 200), new(1000, 0, 1000)], ""), new(0, 0, 200), 200);

        // Nearer the target all the while, but no nearer the corner aimed at.
        var asked = Enumerable.Range(1, 40).Select(i => (At: 200 + (i * 100), Off(990, 400 + (10 * i), 200 + (i * 100), Footing.LeftOut).Replan))
            .First(step => step.Replan is not null);

        Assert.Equal("stuck", asked.Replan);
        Assert.InRange(asked.At, RouteFollower.StuckMilliseconds, 300 + RouteFollower.StuckMilliseconds);
    }

    // Back on the cells while the plan asked for is made: what is left next starts anew.
    [Fact]
    public void TheCellsCrossedWhileAPlanIsMadeEndTheLeftOutGround()
    {
        Following();
        Assert.Equal("off path", Off(300, 200, 100, Footing.LeftOut).Replan);
        Off(320, 220, 200, Footing.Cells);
        follower.Accept(LShape, Start, 250);

        Assert.Equal("off path", Off(340, 240, 300, Footing.Border).Replan);
    }

    // Back on the route over cells, the next left-out ground is planned from anew.
    [Fact]
    public void LeftOutGroundCrossedIsForgottenOnTheCellsOfTheRoute()
    {
        Following();
        Assert.Equal("off path", Off(300, 200, 100, Footing.LeftOut).Replan);
        follower.Accept(LShape, Start, 150);
        Assert.Null(Off(320, 0, 300, Footing.Cells).Replan);

        Assert.Equal("off path", Off(340, 200, 400, Footing.LeftOut).Replan);
    }

    // Past an action crossing the player stands elsewhere: left-out ground there is planned from anew.
    [Fact]
    public void LeftOutGroundIsForgottenAtACrossing()
    {
        Following();
        Assert.Equal("off path", Off(300, 200, 100, Footing.LeftOut).Replan);
        follower.Accept(
            new(RouteOutcome.Found, [new(400, 0, 200), new(800, 0, 200), new(1000, 0, 1000)], "") { Crossings = [new(0, 100)] },
            new(300, 0, 200), 150);
        Assert.NotNull(Off(400, 200, 300, Footing.LeftOut).Crossing);

        Assert.Equal("off path", Off(800, 420, 400, Footing.LeftOut).Replan);
    }

    // Beside a cell it may be a wall's border: a wait of 300 there lost three virtual walks (#2498).
    [Theory]
    [InlineData(Footing.Cells)]
    [InlineData(Footing.Border)]
    [InlineData(Footing.Unknown)]
    public void OnTheCellsBesideThemOrWithNothingKnownLeavingThePathPlansAtOnce(Footing under)
    {
        Following();

        Assert.Equal("off path", Off(300, 200, 100, under).Replan);
    }
}
