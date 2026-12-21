namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The sweep's command line (#1871): a sweep without the story events reads fewer rows as reached, so it is
/// refused with a message naming the fix rather than run.</summary>
[Trait("Category", "Unit")]
public sealed class SweepCommandTests
{
    [Fact]
    public void TheFieldSettingsNamedAreTheOnesOn()
    {
        Assert.Equal("""{"field":{"routeCrossings":true,"shutDoors":true}}""", Sweep.SettingsWith("routeCrossings, shutDoors,routeCrossings"));
        Assert.Equal("""{"field":{}}""", Sweep.SettingsWith(""));
    }

    // #2438: the sweep's walks route through the side dungeons' stairs and warps, a testing setting.
    [Fact]
    public void TheSweepsWalksRouteThroughMoves() =>
        Assert.Equal(Sweep.Settings, Sweep.SettingsWith("routeCrossings,objectiveNeeds,objectiveSideDungeons,routeMoves,followQuest"));

    [Fact]
    public void AWalkHasTheFieldSettingsNamedOnTheCommandLine()
    {
        Assert.Equal(Sweep.SettingsWith("shutDoors"), SweepCommand.SettingsOf(["row", "2", "--field", "shutDoors"]));
        Assert.Equal(Sweep.SettingsWith(""), SweepCommand.SettingsOf(["sweep", "--field", ""]));
        Assert.Equal(Sweep.Settings, SweepCommand.SettingsOf(["row", "2"]));
    }

    [Fact]
    public void TheTableSaysWhichSettingsItsWalksHad() =>
        Assert.Contains("settings `{\"field\":{}}`", CoverageTable.Of([], [], "548ddc95", "route", settings: Sweep.SettingsWith("")),
            StringComparison.Ordinal);

    [Fact]
    public void ASweepWithoutStoryEventsIsRefusedAndSaysHowToMakeThem()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = SweepCommand.Run(["sweep", "--rows-only"], output, error, _ => null);

        Assert.Equal(2, code);
        Assert.Contains("--events", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("Metaphor.StoryFlags", error.ToString(), StringComparison.Ordinal);
        Assert.Equal("", output.ToString());
    }

    // Without story events no stage has a walk to start, so each flag gives a result with no field or player. SweepCommand.Run
    // itself needs the game's files, so it is not run here: it calls Sweep.Stages with Dungeon.Walked (#2392).
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(RealMapsTests.DataFolder(), game: null));

    private static IEnumerable<int> FlagsOf(Dungeon dungeon) => Enumerable.Range(dungeon.FirstFlag, dungeon.LastFlag - dungeon.FirstFlag + 1);

    private static IWalkPlayer NoPlayer() => throw new InvalidOperationException("no stage here has a walk");

    [Fact]
    public void TheSweepWalksTheStagesOfEveryDungeonListedInOrder()
    {
        var stages = Sweep.Stages(Committed.Value, Dungeon.Walked, NoPlayer);

        Assert.Equal(Dungeon.Walked.SelectMany(FlagsOf), stages.Select(stage => stage.Flag));
    }

    [Fact]
    public void ADungeonLeftOutOfTheListIsNotWalked()
    {
        var stages = Sweep.Stages(Committed.Value, [Dungeon.Walked[0]], NoPlayer);

        Assert.Equal(FlagsOf(Dungeon.Walked[0]), stages.Select(stage => stage.Flag));
    }

    [Fact]
    public void TheWalkedListHoldsEachDungeonOnceInStoryOrder() =>
        Assert.Equal(
            ["chapter 1", "the waterway", "the warship", "the temple", "the capital's dungeon"], Dungeon.Walked.Select(dungeon => dungeon.Name));

    [Fact]
    public void EachDungeonsClearNeedsItsOwnLastStagesRow()
    {
        foreach (var dungeon in Dungeon.Walked)
        {
            var last = dungeon.Row(dungeon.LastFlag);
            StoryRow Row(int number, string setter) =>
                new(number, 0, 0, null, [new RowSetter(setter, "call", null, null, null, [], [], [])]);

            Assert.True(dungeon.Clears(Row(last, "x_" + dungeon.Clear + "_yoru")), dungeon.Name);
            Assert.False(dungeon.Clears(Row(last - 1, "x_" + dungeon.Clear)), dungeon.Name);
            foreach (var other in Dungeon.Walked.Where(other => other != dungeon && !other.Clear.Contains(dungeon.Clear, StringComparison.Ordinal)))
            {
                Assert.False(dungeon.Clears(Row(last, "x_" + other.Clear)), $"{dungeon.Name} by {other.Name}");
            }
        }
    }
}
