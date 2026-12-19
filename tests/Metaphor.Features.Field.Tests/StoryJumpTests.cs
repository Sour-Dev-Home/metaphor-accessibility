namespace Metaphor.Features.Field.Tests;

/// <summary>The story jump's flags per row (#1919), from rows shaped as <c>row-setters.json</c>'s. Made-up flags only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class StoryJumpTests
{
    private const string Json = """
        {"rows":[
          {"row":1,"starts":"0x100","endedBy":"0x102","later":null,
            "setters":[{"field":"f_0001_001","trigger":"walk-in","needs":[],"needsOff":["0x200"]}]},
          {"row":2,"starts":"0x102","endedBy":"0x103","later":null,
            "setters":[{"field":null,"trigger":"call","needs":["0x201"],"needsOff":[]}]},
          {"row":3,"starts":"0x103","endedBy":"0x104","later":"0x105",
            "setters":[{"trigger":"talk","needs":["0x202"],"needsOff":["0x201"]},
                       {"trigger":"call","needs":["0x203"],"needsOff":["0x202"]}]},
          {"row":4,"starts":"0x104","endedBy":"0x105","later":null,"setters":[]},
          {"row":5,"starts":"0x105","endedBy":null,"later":null,"setters":[]}
        ]}
        """;

    private static IReadOnlyList<StoryRow> Rows => PredictedSetters.Parse(Json).Rows;

    [Fact]
    public void TheFileGivesEachRowItsFlagsAndItsSettersNeeds()
    {
        var rows = Rows;

        Assert.Equal(5, rows.Count);
        Assert.Equal(new StoryRow(3, 0x103, 0x104, 0x105, rows[2].Needs, rows[2].NeedsOff), rows[2]);
        Assert.Equal([0x202, 0x203], rows[2].Needs);
        Assert.Equal([0x201, 0x202], rows[2].NeedsOff);
    }

    [Fact]
    public void TheFirstRowTurnsOnItsOwnFlagAndOffEveryLaterRowAndWhatItsSetterNeedsOff()
    {
        var flags = StoryJump.FlagsFor(Rows, 1)!;

        Assert.Equal([0x100], flags.On);
        Assert.Equal([0x102, 0x103, 0x104, 0x105, 0x200], flags.Off);
    }

    [Fact]
    public void ALaterRowKeepsEveryEarlierRowFlagAndWhatEarlierSettersNeeded()
    {
        var flags = StoryJump.FlagsFor(Rows, 2)!;

        Assert.Equal([0x100, 0x102, 0x201], flags.On);
        Assert.Equal([0x103, 0x104, 0x105], flags.Off);
    }

    [Fact]
    public void AFlagTheRowsSettersDisagreeOnIsLeftAloneAndTheRowsNeedsOffWinOverEarlierNeeds()
    {
        var flags = StoryJump.FlagsFor(Rows, 3)!;

        // 0x202: one setter needs it on, the other off. 0x201: row 2 needed it on, row 3 needs it off.
        Assert.Equal([0x100, 0x102, 0x103, 0x203], flags.On);
        Assert.Equal([0x104, 0x105, 0x201], flags.Off);
    }

    [Fact]
    public void ARowsLaterFlagStaysOffUntilTheRowItStarts()
    {
        var fourth = StoryJump.FlagsFor(Rows, 4)!;
        var fifth = StoryJump.FlagsFor(Rows, 5)!;

        Assert.Contains(0x105, fourth.Off);
        Assert.Contains(0x105, fifth.On);
        Assert.Empty(fifth.Off);
    }

    [Fact]
    public void NoRowOfThatNumberGivesNothing() => Assert.Null(StoryJump.FlagsFor(Rows, 9));

    [Fact]
    public void TheRealFileGivesEveryRowFlagsThatPutItAtThatRow()
    {
        var path = Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives", PredictedSetters.FileName);
        var rows = PredictedSetters.Parse(File.ReadAllText(path)).Rows;

        // Every field objective row to the end of the game (#2226, docs/findings/chapters-whole-game-static.md).
        Assert.Equal(95, rows.Count);
        foreach (var row in rows)
        {
            var flags = StoryJump.FlagsFor(rows, row.Number)!;
            var set = flags.On.ToHashSet();
            Assert.Empty(flags.On.Intersect(flags.Off));
            Assert.Equal(row.Number, StoryJump.Current(rows, f => set.Contains(f)));
        }
    }

    [Fact]
    public void TheCurrentRowIsTheOneWithTheHighestSetOwnFlag()
    {
        var set = new HashSet<int> { 0x100, 0x103 };

        Assert.Equal(3, StoryJump.Current(Rows, f => set.Contains(f)));
        Assert.Null(StoryJump.Current(Rows, _ => false));
        Assert.Null(StoryJump.Current(Rows, _ => null));
    }

    [Theory]
    [InlineData(null, true, 1)]
    [InlineData(null, false, null)]
    [InlineData(2, true, 3)]
    [InlineData(2, false, 1)]
    [InlineData(5, true, null)]
    [InlineData(1, false, null)]
    public void StepsMoveOneRowAndStopAtTheEnds(int? current, bool forward, int? expected) =>
        Assert.Equal(expected, StoryJump.Step(Rows, current, forward));
}
