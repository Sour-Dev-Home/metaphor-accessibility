namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The nights of rows 65, 72 and 93 (#2348) over the committed data (game build 548ddc95).</summary>
[Trait("Category", "Unit")]
public sealed class NightRestsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    [Fact]
    public void TheVillagesNightsPassAtItsInnUntilTheSixthsNight()
    {
        var walks = Committed.Value;
        // Row 65 starts on 08-19 yoru with the player on map 12 (f_0004_001), whose door PAGAN01_INN01 leads to the inn's
        // map 43 (f_0014_001); day_06_yoru sets 0x11d2 (data/calendar/schedule.json).
        var plan = Time(walks).Plan(walks.Rows.Single(any => any.Row == 65));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Contains("rest at map 43 collision_001", plan.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTheatresNightPassesAtTheInnItsLastEventSendsThePlayerTo()
    {
        var walks = Committed.Value;
        // 09-10 yoru places the player on map 198 (f_0158_001); f_0158_003's e_3 (row 71) sends them to map 49
        // (f_0015_001); day_11_yoru sets 0x11dc.
        var plan = Time(walks).Plan(walks.Rows.Single(any => any.Row == 72));

        Assert.True(plan.Reached, plan.Problem);
        Assert.Contains("rest at map 49 collision_Bed", plan.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLastBattlesNightSaysTheScheduleLoadsNoFieldUntilTheRowsEnd()
    {
        var walks = Committed.Value;
        // day_26_yoru fights the last battle and leaves the player in the study (map 58); no slot from 10-27 to 12-35 asa,
        // which sets 0x1208, loads a field.
        var plan = Time(walks).Plan(walks.Rows.Single(any => any.Row == 93));

        Assert.False(plan.Reached);
        Assert.Contains("no slot loads a field before 12-35 asa", plan.Problem, StringComparison.Ordinal);
    }

    private static TimeWalks Time(RealWalks walks)
    {
        var data = RealMapsTests.DataFolder();
        return new(
            GameSchedule.Load(Path.Combine(data, "calendar", "schedule.json")), TravelPath.Load(Path.Combine(data, "travel")),
            RestSpot.Of(walks.World), walks.Rows, _ => true, walks.World.FieldOf);
    }
}
