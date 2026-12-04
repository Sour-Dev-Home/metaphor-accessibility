namespace Metaphor.Core.Tests;

/// <summary>The in-game date (#192): the day count, its weekday and the time of day as the game-data block holds them,
/// with the calendar's month and day (docs/findings/calendar-date-time-and-quests-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class GameDateTests
{
    [Theory]
    [InlineData(1, 6, 2)] // slot 4 on 2026-11-22, shown 06/02, and the HUD on 2026-12-03
    [InlineData(124, 10, 5)] // the autosave, shown 10/05
    [InlineData(0, 6, 1)]
    [InlineData(214, 12, 35)] // the last month has 35 days
    public void TheMonthAndDayAreTheCalendarsWithoutLeadingZeros(int day, int month, int dayOfMonth)
    {
        var date = GameDate.From(day, day % 5, 3)!;

        Assert.Equal((month, dayOfMonth), (date.Month, date.Day));
        Assert.Equal($"month {month}, day {dayOfMonth}", date.DateWords);
    }

    [Fact]
    public void TheLabelsAreTheGamesWeekdayAndTimeOfDayLabels()
    {
        var date = GameDate.From(1, 1, 3)!;

        Assert.Equal(("System_General_Week_02", "System_General_Time_04"), (date.WeekdayLabel, date.TimeOfDayLabel));
    }

    [Theory]
    [InlineData(1, 2, 3)] // the weekday isn't the day count mod 5
    [InlineData(1, 1, 7)] // past the seven times of day
    [InlineData(1, 1, -1)]
    [InlineData(-1, 4, 3)]
    [InlineData(365 * 10 + 5, 0, 3)] // past ten years: not a date
    public void AReadOutOfRangeIsNoDate(int day, int weekday, int time)
    {
        Assert.Null(GameDate.From(day, weekday, time));
    }
}
