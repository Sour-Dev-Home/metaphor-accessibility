using Metaphor.Core;

namespace Metaphor.Features.Field.Tests;

/// <summary>A spot's gates against the date and the story flags (#2247), as docs/findings/people-placements-static.md
/// reads the engine's test. Made-up gates, flags and dates only.</summary>
[Trait("Category", "Unit")]
public sealed class PlacementCheckTests
{
    private static readonly GameDate Morning = GameDate.From(12, 2, 1)!;

    private static PlacementGates Gates(
        int slots = PlacementGates.AllSlots, int weekdays = PlacementGates.AllWeekdays, int weather = PlacementGates.AllWeather,
        int[]? from = null, int[]? until = null, (int?, int?)[]? hidden = null, (int?, int?)? days = null,
        (int?, int?)[]? hiddenDays = null, int holiday = 0) =>
        new(slots, weekdays, weather, from ?? [], until ?? [], hidden ?? [], days, hiddenDays ?? [], holiday);

    private static PlacementCheck Check(PlacementGates gates, GameDate? date = null, params int[] on) =>
        PlacementCheck.Of(gates, date ?? Morning, flag => on.Contains(flag));

    [Fact]
    public void EveryGateOpenIsHere() => Assert.Equal(PlacementState.Here, Check(Gates()).State);

    [Fact]
    public void TheWrongTimeOfDayIsNotNow() =>
        Assert.Equal(new PlacementCheck(PlacementState.NotNow, WrongSlot: true), Check(Gates(slots: PlacementGates.NightSlots)));

    [Fact]
    public void TheWrongWeekdayIsNotNow() =>
        Assert.Equal(new PlacementCheck(PlacementState.NotNow, WrongWeekday: true), Check(Gates(weekdays: 0b00011)));

    [Fact]
    public void AnEmptyListNeverPasses() => Assert.Equal(PlacementState.Gone, Check(Gates(slots: 0)).State);

    [Fact]
    public void FromAndUntilFlagsBound()
    {
        Assert.Equal(PlacementState.Gone, Check(Gates(from: [0x10])).State);
        Assert.Equal(PlacementState.Here, Check(Gates(from: [0x10]), null, 0x10).State);
        Assert.Equal(PlacementState.Gone, Check(Gates(from: [0x10], until: [0x11]), null, 0x10, 0x11).State);
    }

    [Fact]
    public void AHidingPairHidesWhileTheFirstIsOnAndTheSecondOff()
    {
        Assert.Equal(PlacementState.Gone, Check(Gates(hidden: [(0x10, 0x11)]), null, 0x10).State);
        Assert.Equal(PlacementState.Here, Check(Gates(hidden: [(0x10, 0x11)]), null, 0x10, 0x11).State);
        Assert.Equal(PlacementState.Here, Check(Gates(hidden: [(0x10, 0x11)])).State);
        Assert.Equal(PlacementState.Gone, Check(Gates(hidden: [(null, 0x11)])).State);
        Assert.Equal(PlacementState.Gone, Check(Gates(hidden: [(0x10, null)]), null, 0x10).State);
    }

    [Fact]
    public void TheDayWindowsBound()
    {
        Assert.Equal(PlacementState.Here, Check(Gates(days: (10, 13))).State);
        Assert.Equal(PlacementState.Gone, Check(Gates(days: (null, 12))).State);
        Assert.Equal(PlacementState.Gone, Check(Gates(hiddenDays: [(12, null)])).State);
    }

    [Fact]
    public void AFlagThatFailsWinsOverAnUnreadDate() =>
        Assert.Equal(PlacementState.Gone,
            PlacementCheck.Of(Gates(slots: PlacementGates.DaySlots, from: [0x10]), null, _ => false).State);

    [Fact]
    public void AnUnreadDateIsUnknownOnlyWhereADateGateLimits()
    {
        Assert.Equal(PlacementState.Unknown, PlacementCheck.Of(Gates(slots: PlacementGates.DaySlots), null, _ => false).State);
        Assert.Equal(PlacementState.Here, PlacementCheck.Of(Gates(), null, _ => false).State);
    }

    [Fact]
    public void TheWeatherAndAHolidayAreUnknownUnlessRead()
    {
        Assert.Equal(PlacementState.Unknown, Check(Gates(weather: 0b0011)).State);
        Assert.Equal(PlacementState.Gone, PlacementCheck.Of(Gates(weather: 0b0011), Morning, _ => false, weather: 5).State);
        Assert.Equal(PlacementState.Here, PlacementCheck.Of(Gates(weather: 0b0011), Morning, _ => false, weather: 8).State);
        Assert.Equal(PlacementState.Unknown, Check(Gates(holiday: 2)).State);
    }
}
