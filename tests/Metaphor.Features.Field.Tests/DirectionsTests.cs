using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>#2450: directions from the player's facing as clock hours, 12 ahead, 3 right, 6 behind and 9 left, or as
/// the words; one helper for every line that says one. Bearings are left positive.</summary>
[Trait("Category", "Unit")]
public sealed class DirectionsTests
{
    private const double Hour = Math.PI / 6;
    private const double Tiny = 1e-6;

    // Each hour's sector spans 15 degrees each side of it: just inside both edges gives the hour.
    [Theory]
    [InlineData(12)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void EachHourHoldsTheBearingsUpToHalfAnHourEitherSide(int hour)
    {
        var centre = -hour * Hour; // clockwise is right, so negative

        Assert.Equal(hour, Directions.Hour(centre));
        Assert.Equal(hour, Directions.Hour(centre + (Hour / 2) - Tiny));
        Assert.Equal(hour, Directions.Hour(centre - (Hour / 2) + Tiny));
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(Math.PI / 2, 9)]
    [InlineData(-Math.PI / 2, 3)]
    [InlineData(Math.PI, 6)]
    [InlineData(-Math.PI, 6)]
    [InlineData(2 * Math.PI, 12)]
    public void TheQuarterBearingsAreTheQuarterHours(double bearing, int hour)
    {
        Assert.Equal(hour, Directions.Hour(bearing));
    }

    [Fact]
    public void ABearingOnTheLineBetweenTwoHoursGoesToTheLaterOneClockwise()
    {
        Assert.Equal(1, Directions.Hour(-Hour / 2));
        Assert.Equal(12, Directions.Hour(Hour / 2));
    }

    [Fact]
    public void TheWordsAreUnchangedAndTheClockSaysTheHour()
    {
        Assert.Equal("ahead-left", Directions.Word(Math.PI / 4, clock: false));
        Assert.Equal("10 o'clock", Directions.Word(Math.PI / 3, clock: true));
        Assert.Equal("5 steps ahead-left", Directions.Steps(5, Math.PI / 4, clock: false));
        Assert.Equal("2 o'clock, 1 step", Directions.Steps(1, -Math.PI / 3, clock: true));
    }

    [Fact]
    public void ACalloutsSideIsAnHourOrTheWordsAndNothingBehind()
    {
        Assert.Equal("on the left", EdgeCalloutScan.Side(Math.PI / 2));
        Assert.Equal("at 9 o'clock", EdgeCalloutScan.Side(Math.PI / 2, clock: true));
        Assert.Equal("ahead", EdgeCalloutScan.Side(0));
        Assert.Equal("at 12 o'clock", EdgeCalloutScan.Side(0, clock: true));
        Assert.Null(EdgeCalloutScan.Side(Math.PI, clock: true));
    }

    [Fact]
    public void SidePathsAndDropsSayTheirHour()
    {
        Assert.Equal(SidePaths.LeftText, SidePaths.Text(SidePathKind.OpeningLeft));
        Assert.Equal(SidePaths.DeadEndText, SidePaths.Text(SidePathKind.DeadEnd));
        Assert.Equal("Opening at 9 o'clock", SidePaths.Text(SidePathKind.OpeningLeft, clock: true));
        Assert.Equal("Opening at 3 o'clock", SidePaths.Text(SidePathKind.OpeningRight, clock: true));
        Assert.Equal("Dead end at 12 o'clock", SidePaths.Text(SidePathKind.DeadEnd, clock: true));
        Assert.Equal(EdgeCalloutScan.DropText, EdgeCalloutScan.DropWords(LedgeBand.Fall));
        Assert.Equal("High drop at 12 o'clock", EdgeCalloutScan.DropWords(LedgeBand.High, clock: true));
    }

    [Fact]
    public void AListRowWithClockHoursPutsTheHourBeforeTheSteps()
    {
        var door = new NearbyThing(new FieldUnit(FieldKind.Door, 0, 0, 500), 500, -Math.PI / 3, InReach: false);

        Assert.Equal("Door, 2 o'clock, 5 steps", door.Text(clock: true));
        Assert.Equal("Door, 5 steps ahead-right", door.Text());
    }
}
