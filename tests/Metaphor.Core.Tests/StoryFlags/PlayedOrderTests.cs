using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>Step 6 of #1870: the predicted row order against a played new game's trail. A hand-made trail and rows
/// only, with made-up flags, fields and scene ids, never a session's.</summary>
[Trait("Category", "Unit")]
public sealed class PlayedOrderTests
{
    private const string Rows = """
        {"format":1,"rows":[
          {"row":1,"starts":"0x100","endedBy":"0x101","later":null,"setters":[{"field":"f_0001_001","trigger":"walk-in"}]},
          {"row":2,"starts":"0x101","endedBy":"0x102","later":null,"setters":[{"field":"f_0002_001","trigger":"talk"}]},
          {"row":3,"starts":"0x102","endedBy":"0x103","later":"0x104","setters":[{"field":null,"trigger":"calendar"}]},
          {"row":4,"starts":"0x104","endedBy":null,"later":null,"setters":[]}
        ]}
        """;

    private static readonly string[] Trail =
    [
        """{"ms":1,"why":"story","what":"e00","field":null,"row":0,"data":{"set":"0x100","more":"900"}}""",
        """{"ms":2,"why":"story","what":"map","field":"f_0009_001","row":40,"data":{"set":"0x101,0x102,0x104"}}""",
        """{"ms":3,"why":"move","what":"","field":"f_0001_001","row":0}""",
        """{"ms":4,"why":"story","what":"e00","field":null,"row":0,"data":{"set":"0x100","more":"900"}}""",
        """{"ms":5,"why":"story","what":"e01","field":"f_0001_001","row":0,"data":{"set":"0x100","cleared":"0x5"}}""",
        """{"ms":6,"why":"story","what":"e02","field":"f_0001_001","row":2,"data":{"set":"0x101"}}""",
        """{"ms":7,"why":"story","what":"map","field":"f_0003_001","row":3,"data":{"set":"0x102,0x7"}}""",
        """{"ms":8,"why":"story","what":"e03","field":"f_0003_001","row":4,"data":{"set":"0x104"}}""",
        """{"ms":9,"why":"story","what":"e00","field":null,"row":0,"data":{"set":"0x100"}}""",
        """{"ms":10,"why":"story","what":"map","field":"f_0009_001","row":2,"data":{"set":"0x101,0x102,0x104","more":"40"}}""",
        "not json",
    ];

    [Fact]
    public void TheRowsTakeTheirLaterFlagWhenTheyHaveOneAndSkipTheLastRow()
    {
        var rows = PlayedOrder.Rows(Rows);

        Assert.Equal(["1:0x101", "2:0x102", "3:0x104"], rows.Select(r => $"{r.Row}:0x{r.Ends:x}"));
        Assert.Empty(rows[2].Fields);
        Assert.Equal(["calendar"], rows[2].Triggers);
    }

    [Fact]
    public void TheNewGameIsTheRunFromRowZeroAndALoadEndsARun()
    {
        var result = PlayedOrder.Compare(PlayedOrder.Rows(Rows), PlayedOrder.Story(Trail));

        // The first run's jump past the rows is a load, and so is the last run's snapshot cut short after its start:
        // neither one's flags are the new game's, though the last run would end as many rows.
        Assert.Equal(["1:e02:field", "2:map:elsewhere", "3:e03:unplaced"],
            result.Ended.Select(e => $"{e.Row.Row}:{e.Seen.What}:{e.Verdict}"));
        Assert.True(result.InOrder);
        Assert.Equal(1, result.CutSnapshots);
    }

    [Fact]
    public void TheCommandPrintsTheComparisonOfATrailFile()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-played-");
        try
        {
            var trail = Path.Combine(folder.FullName, "trail.txt");
            var rows = Path.Combine(folder.FullName, "row-setters.json");
            File.WriteAllLines(trail, Trail);
            File.WriteAllText(rows, Rows);
            using var output = new StringWriter();

            Assert.Equal(0, StoryFlagsCommand.Run(["--played", trail, rows], output, TextWriter.Null));
            Assert.EndsWith("rows ended 3 of 3; in predicted order: yes; at a setter's field 1, elsewhere 1, unplaced 1; " +
                "snapshots cut short 1\n", output.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, StoryFlagsCommand.Run(["--played", trail, "missing.json"], TextWriter.Null, TextWriter.Null));
            File.WriteAllText(rows, """{"rows":[{"row":1,"endedBy":"0x101"}]}""");
            Assert.Equal(2, StoryFlagsCommand.Run(["--played", trail, rows], TextWriter.Null, TextWriter.Null));
            File.WriteAllText(rows, "not json");
            Assert.Equal(2, StoryFlagsCommand.Run(["--played", trail, rows], TextWriter.Null, TextWriter.Null));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void RowsSeenEndedOutOfOrderAreSaid()
    {
        string[] trail =
        [
            """{"ms":1,"why":"story","what":"e00","field":"f_0001_001","row":0,"data":{"set":"0x100"}}""",
            """{"ms":2,"why":"story","what":"e01","field":"f_0002_001","row":0,"data":{"set":"0x102"}}""",
            """{"ms":3,"why":"story","what":"e02","field":"f_0001_001","row":2,"data":{"set":"0x101"}}""",
        ];

        var result = PlayedOrder.Compare(PlayedOrder.Rows(Rows), PlayedOrder.Story(trail));

        Assert.False(result.InOrder);
        Assert.Equal(
            "row 2 ended by 0x102 at e01 on f_0002_001: field\n" +
            "row 1 ended by 0x101 at e02 on f_0001_001: field\n" +
            "rows ended 2 of 3; in predicted order: no; at a setter's field 2, elsewhere 0, unplaced 0; " +
            "snapshots cut short 0\n",
            PlayedOrder.Report(result));
    }
}
