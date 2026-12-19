using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>Validation (b) of #1870 across several trails: each pair of neighbouring objective rows, ordered by the
/// sets a trail saw live. Hand-made trails and rows only, with made-up flags, fields and names, never a session's.</summary>
[Trait("Category", "Unit")]
public sealed class PlayedPairsTests
{
    private const string Rows = """
        {"format":1,"rows":[
          {"row":1,"starts":"0x100","endedBy":"0x101","later":null,"setters":[]},
          {"row":2,"starts":"0x101","endedBy":"0x102","later":null,"setters":[]},
          {"row":3,"starts":"0x102","endedBy":"0x103","later":"0x104","setters":[]},
          {"row":4,"starts":"0x104","endedBy":"0x105","later":null,"setters":[]},
          {"row":5,"starts":"0x105","endedBy":"0x106","later":null,"setters":[]},
          {"row":6,"starts":"0x106","endedBy":"0x107","later":null,"setters":[]}
        ]}
        """;

    // storyflag lines: an old trail's load tagged as a scene (more than three row flags at once), a load's batch, then
    // rows 1 and 2 live, a clear (a new game), then row 4 and 5 together.
    private static readonly string[] FlagTrail =
    [
        Flag(0, "0x101", "1", "evt:e00"), Flag(0, "0x102", "1", "evt:e00"), Flag(0, "0x105", "1", "evt:e00"),
        Flag(0, "0x106", "1", "evt:e00"),
        Flag(1, "0x101", "1", "load"), Flag(1, "0x102", "1", "load"),
        Flag(2, "0x101", "1", "talk:A"), Flag(3, "0x102", "1", "evt:e01"),
        Flag(4, "0x101", "0", "battle:x"),
        Flag(5, "0x105", "1", "evt:e02"), Flag(5, "0x106", "1", "evt:e02"),
        """{"ms":6,"why":"story","what":"map","field":null,"row":9,"data":{"set":"0x107,0x105"}}""",
        "not json",
    ];

    // story lines only (an older trail): row 3's later flag before row 2's, which is out of order; then the
    // row falls (a load), so that line's set counts for nothing.
    private static readonly string[] StoryTrail =
    [
        """{"ms":1,"why":"story","what":"e00","field":null,"row":0,"data":{"set":"0x100","more":"900"}}""",
        """{"ms":2,"why":"story","what":"e01","field":null,"row":1,"data":{"set":"0x104"}}""",
        """{"ms":3,"why":"story","what":"map","field":null,"row":2,"data":{"set":"0x102"}}""",
        """{"ms":4,"why":"story","what":"map","field":null,"row":1,"data":{"set":"0x105"}}""",
        """{"ms":5,"why":"story","what":"map","field":null,"row":4,"data":{"set":"0x106"}}""",
    ];

    private static string Flag(long ms, string flag, string on, string last) =>
        $$"""{"ms":{{ms}},"why":"storyflag","what":"{{flag}}","data":{"on":"{{on}}","last":"{{last}}"},"field":null,"row":null}""";

    [Fact]
    public void ALoadOrAClearEndsAStretchAndALoadsSetsCountForNothing()
    {
        var stretches = PlayedPairs.Stretches(FlagTrail, new HashSet<int> { 0x101, 0x102, 0x105, 0x106, 0x107 });

        Assert.Equal(["0x101@2,0x102@3", "0x105@5,0x106@5"],
            stretches.Select(s => string.Join(',', s.OrderBy(p => p.Key).Select(p => $"0x{p.Key:x}@{p.Value}"))));
    }

    [Fact]
    public void ATrailWithoutStoryflagLinesFallsBackToItsStoryLinesWhereACutOrFallingRowIsALoad()
    {
        var stretches = PlayedPairs.Stretches(StoryTrail, new HashSet<int> { 0x100, 0x102, 0x104, 0x105, 0x106 });

        Assert.Equal(["0x102@3,0x104@2", "0x106@5"],
            stretches.Select(s => string.Join(',', s.OrderBy(p => p.Key).Select(p => $"0x{p.Key:x}@{p.Value}"))));
    }

    [Fact]
    public void EachPairOfNeighbouringRowsIsInOrderOutOfOrderTogetherOrNotSeen()
    {
        var rows = PlayedOrder.Rows(Rows);
        var result = PlayedPairs.Compare(rows, 1, 6, [PlayedPairs.Stretches(FlagTrail, PlayedPairs.Flags(rows)),
            PlayedPairs.Stretches(StoryTrail, PlayedPairs.Flags(rows))]);

        Assert.Equal(["1-2 in order 1", "2-3 out of order 1", "3-4 not seen 0", "4-5 together 1", "5-6 not seen 0"],
            result.Pairs.Select(p => $"{p.From}-{p.To} {p.Verdict} {p.Trails}"));
        Assert.Equal("rows 1 to 6: pairs in order 1, out of order 1, together 1, not seen 2\n",
            PlayedPairs.Report(result).Split('\n')[^2] + "\n");
    }

    [Fact]
    public void ALiveSetAfterALoadStillTaggedLoadCountsByItsRowAndThreeAtOnceIsLive()
    {
        string[] trail =
        [
            Flag(1, "0x101", "1", "load"),
            """{"ms":2,"why":"storyflag","what":"0x102","data":{"on":"1","last":"load","row":"2"}}""",
            """{"ms":"bad","why":"storyflag","what":"0x103"}""",
            Flag(3, "0x104", "1", "evt:e01"), Flag(3, "0x105", "1", "evt:e01"), Flag(3, "0x106", "1", "evt:e01"),
        ];

        var stretches = PlayedPairs.Stretches(trail, new HashSet<int> { 0x101, 0x102, 0x104, 0x105, 0x106 });

        Assert.Equal(["0x102@2,0x104@3,0x105@3,0x106@3"],
            stretches.Select(s => string.Join(',', s.OrderBy(p => p.Key).Select(p => $"0x{p.Key:x}@{p.Value}"))));
    }

    [Fact]
    public void OneTrailOutOfOrderOutweighsAnotherInOrderAndInOrderOutweighsTogether()
    {
        var rows = PlayedOrder.Rows(Rows);
        IReadOnlyDictionary<int, long> inOrder = new Dictionary<int, long> { [0x101] = 1, [0x102] = 2 };
        IReadOnlyDictionary<int, long> outOfOrder = new Dictionary<int, long> { [0x101] = 2, [0x102] = 1 };
        IReadOnlyDictionary<int, long> together = new Dictionary<int, long> { [0x101] = 1, [0x102] = 1 };

        Assert.Equal("out of order 1", Verdict(PlayedPairs.Compare(rows, 1, 2, [[inOrder], [outOfOrder], [inOrder]])));
        Assert.Equal("out of order 1", Verdict(PlayedPairs.Compare(rows, 1, 2, [[inOrder, outOfOrder]])));
        Assert.Equal("in order 1", Verdict(PlayedPairs.Compare(rows, 1, 2, [[together], [inOrder]])));
    }

    private static string Verdict(PlayedPairsResult result) => $"{result.Pairs[0].Verdict} {result.Pairs[0].Trails}";

    [Fact]
    public void TheCommandReadsEveryTrailAndRefusesABadRange()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-pairs-");
        try
        {
            var one = Path.Combine(folder.FullName, "one.txt");
            var two = Path.Combine(folder.FullName, "two.txt");
            var rows = Path.Combine(folder.FullName, "row-setters.json");
            File.WriteAllLines(one, FlagTrail);
            File.WriteAllLines(two, StoryTrail);
            File.WriteAllText(rows, Rows);
            using var output = new StringWriter();

            Assert.Equal(0, StoryFlagsCommand.Run(["--played-pairs", rows, "1-3", one, two], output, TextWriter.Null));
            Assert.Equal("row 1 -> row 2: in order (1 of 2 trails)\nrow 2 -> row 3: out of order (1 of 2 trails)\n" +
                "rows 1 to 3: pairs in order 1, out of order 1, together 0, not seen 0\n", output.ToString());
            Assert.Equal(2, StoryFlagsCommand.Run(["--played-pairs", rows, "3-1", one], TextWriter.Null, TextWriter.Null));
            Assert.Equal(2, StoryFlagsCommand.Run(["--played-pairs", rows, "1-3"], TextWriter.Null, TextWriter.Null));
            Assert.Equal(2, StoryFlagsCommand.Run(["--played-pairs", rows, "1-3", "missing.txt"], TextWriter.Null, TextWriter.Null));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
