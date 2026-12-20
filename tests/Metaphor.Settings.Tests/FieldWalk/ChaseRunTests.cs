namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual run of the timed run on map 146 (#2042), over the course read from the map's layout and scripts
/// (game build 548ddc95…) and the speed and touch cost measured in the run logged on 2026-12-17
/// (docs/findings/timed-run-map-146-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class ChaseRunTests
{
    private static ChaseResult NoInput(double speed, double hitCost) =>
        ChaseRun.Run(ChaseCourse.Map146, ChaseCourse.NoInputLine, speed, hitCost);

    [Fact]
    public void TheNoInputLineTouchesTheSixObstaclesTheLoggedRunBrokeInItsOrder()
    {
        var run = NoInput(ChaseCourse.MeasuredSpeed, ChaseCourse.MeasuredHitCost);

        Assert.Equal([3, 18, 20, 8, 21, 13], run.Hits);
    }

    [Fact]
    public void AtTheMeasuredSpeedAndCostTheRunSurvivesWithAFifthOfASecondAtPiece15()
    {
        var run = NoInput(ChaseCourse.MeasuredSpeed, ChaseCourse.MeasuredHitCost);

        Assert.True(run.Survives);
        Assert.Equal(15, run.Tightest.Piece.Number);
        Assert.Equal(5, run.Tightest.Hits);
        Assert.InRange(run.Tightest.Spare, 0.17, 0.19);
    }

    [Fact]
    public void AtTheMeasuredSpeedATouchMayCostAtMostAboutAQuarterOfASecond()
    {
        Assert.InRange(ChaseRun.MostHitCost(ChaseCourse.Map146, ChaseCourse.NoInputLine, ChaseCourse.MeasuredSpeed),
            0.22, 0.23);
        // At the 1,200 units a second logged on map 141, the run would have far more room.
        Assert.InRange(ChaseRun.MostHitCost(ChaseCourse.Map146, ChaseCourse.NoInputLine, 1200), 0.64, 0.65);
    }

    [Fact]
    public void ADearerTouchLeavesThePlayerOnPiece15AsItDropsButOffItBeforeTheCheck()
    {
        // About what a touch would cost at the 0.8 rate of the harder difficulties.
        var run = NoInput(ChaseCourse.MeasuredSpeed, 0.25);

        Assert.False(run.Survives);
        Assert.Equal(15, run.Tightest.Piece.Number);
        Assert.InRange(run.Tightest.Spare, -0.13, -0.11);
        Assert.InRange(run.Tightest.SpareToCheck, 0.17, 0.19);
    }

    [Fact]
    public void WithFreeTouchesEveryPieceIsLeftInTimeAndTheFirstIsTheTightest()
    {
        var run = NoInput(ChaseCourse.MeasuredSpeed, hitCost: 0);

        Assert.All(run.Margins, margin => Assert.True(margin.Spare > 0));
        Assert.Equal(2, run.Tightest.Piece.Number);
        Assert.Equal(0, run.Tightest.Hits);
    }

    [Fact]
    public void ACourseWithNoObstaclesBoundsNoTouchAndOneWithAnUnreachablePieceBoundsEveryTouch()
    {
        var empty = ChaseCourse.Map146 with { Obstacles = [] };
        var tooSoon = empty with { Pieces = [new ChasePiece(2, -6000, DropsAt: 0.1, ChecksAt: 0.5)] };

        Assert.Equal(double.PositiveInfinity, ChaseRun.MostHitCost(empty, ChaseCourse.NoInputLine, 972));
        Assert.Equal(double.NegativeInfinity, ChaseRun.MostHitCost(tooSoon, ChaseCourse.NoInputLine, 972));
    }
}
