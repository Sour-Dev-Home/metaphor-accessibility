using Metaphor.Core.Logging;

namespace Metaphor.Features.Field.Tests;

/// <summary>The dev-mode story flag log (#1870 step 7): each change of a flag <c>row-setters.json</c> names, with the
/// last interaction and, for a set, how it compares with the predicted setters. Made-up flags, fields and names only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class StoryFlagLogTests
{
    private const string Rows = """
        {"rows":[
          {"row":1,"starts":"0x100","endedBy":"0x101","later":null,
            "setters":[{"field":"f_0001_001","trigger":"walk-in","key":"c001","needs":["0x200"],"needsOff":["0x201"]},
                       {"field":null,"trigger":"call","key":null}]},
          {"row":2,"starts":"0x101","endedBy":"0x102","later":"0x103","setters":[{"field":null,"trigger":"calendar"}]},
          {"row":3,"starts":"0x103","endedBy":null,"later":null,"setters":[]}
        ]}
        """;

    private readonly StandInReads reads = new();
    private readonly PlaythroughEvents events = new();
    private readonly List<PlaythroughEvent> heard = [];
    private readonly StoryFlagLog log;
    private string? field = "f_0001_001";
    private long now = 1000;

    public StoryFlagLogTests()
    {
        events.Raised += e =>
        {
            if (e.Why == "storyflag")
            {
                heard.Add(e);
            }
        };
        log = new StoryFlagLog(reads, PredictedSetters.Parse(Rows), () => field, events, () => now);
    }

    private sealed class StandInReads : IPlaythroughProbeReads
    {
        public byte[]? Flags { get; set; } = new byte[PlaythroughProbeLayout.StoryFlagBytes];

        public int Reads { get; private set; }

        public byte[]? StoryFlags()
        {
            Reads++;
            return Flags is null ? null : (byte[])Flags.Clone();
        }

        public byte[]? QuestRecords() => null;

        public BgmState? Bgm() => null;

        public void Set(int flag, bool on)
        {
            if (on)
            {
                Flags![flag >> 3] |= (byte)(1 << (flag & 7));
            }
            else
            {
                Flags![flag >> 3] &= (byte)~(1 << (flag & 7));
            }
        }
    }

    private void Poll()
    {
        log.Poll();
        now += StoryFlagLog.PollMilliseconds;
    }

    private static string? Data(PlaythroughEvent e, string key) =>
        e.Data?.FirstOrDefault(p => p.Key == key) is { Key: not null } pair ? pair.Value : null;

    [Fact]
    public void TheFileNamesRowFlagsEndingFlagsAndWhatSettersNeed()
    {
        var predicted = PredictedSetters.Parse(Rows);

        Assert.Equal([0x100, 0x101, 0x103, 0x200, 0x201], predicted.Watched.Order());
        Assert.Equal(1, predicted.Ending(0x101)?.Row);
        Assert.Equal(2, predicted.Ending(0x103)?.Row);
        Assert.Null(predicted.Ending(0x102));
    }

    [Theory]
    [InlineData("f_0002_001", "field")]
    [InlineData("f_0011_007", "field")]
    [InlineData("f_0003_001", "mismatch")]
    public void ASetterWithSeveralCandidateFieldsMatchesAnyOfThem(string at, string verdict)
    {
        const string TwoFields = """
            {"rows":[{"row":23,"starts":"0x100","endedBy":"0x101","later":null,"setters":[
              {"id":"npc_BARRACK:talk01","field":"f_0002_001","trigger":"talk","key":"npc_BARRACK"},
              {"id":"npc_BARRACK:talk01","field":"f_0011_007","trigger":"talk","key":"npc_BARRACK"}]}]}
            """;

        Assert.Equal(verdict, PredictedSetters.Parse(TwoFields).Verdict(0x101, at));
    }

    [Theory]
    [InlineData(0x101, "f_0001_001", "field")]
    [InlineData(0x101, "f_0002_001", "mismatch")]
    [InlineData(0x101, null, "mismatch")]
    [InlineData(0x103, "f_0001_001", "unplaced")]
    [InlineData(0x100, "f_0001_001", "unpredicted")]
    public void AVerdictComparesTheFieldWithTheSetters(int flag, string? at, string verdict) =>
        Assert.Equal(verdict, PredictedSetters.Parse(Rows).Verdict(flag, at));

    [Fact]
    public void TheFirstReadIsTheBaselineAndSaysNothing()
    {
        reads.Set(0x101, true);

        Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void ASetOnASettersFieldSaysTheRowTheVerdictAndTheLastInteraction()
    {
        Poll();
        events.Raise(new PlaythroughEvent("evt", "e01_001"));
        events.Raise(new PlaythroughEvent("talk", "Someone"));
        // Not interactions: the trail's own lines and the log's own events.
        events.Raise(new PlaythroughEvent("move"));
        events.Raise(new PlaythroughEvent("scene", "e01_002"));
        reads.Set(0x101, true);

        Poll();

        var e = Assert.Single(heard);
        Assert.Equal("0x101", e.What);
        Assert.Equal("1", Data(e, "on"));
        Assert.Equal("1", Data(e, "row"));
        Assert.Equal("field", Data(e, "verdict"));
        Assert.Equal("f_0001_001:walk-in,call", Data(e, "predicted"));
        Assert.Equal("talk:Someone", Data(e, "last"));
    }

    [Fact]
    public void ASetElsewhereIsAMismatchAndAClearOrAnUnwatchedFlagSaysNoVerdict()
    {
        reads.Set(0x200, true);
        Poll();
        field = "f_0009_001";
        reads.Set(0x101, true);
        reads.Set(0x200, false);
        reads.Set(0x300, true);

        Poll();

        Assert.Equal(["0x101:1:mismatch", "0x200:0:"],
            heard.Select(e => $"{e.What}:{Data(e, "on")}:{Data(e, "verdict")}"));
    }

    [Fact]
    public void ItReadsAtMostEveryPollInterval()
    {
        log.Poll();
        log.Poll();
        now += StoryFlagLog.PollMilliseconds;
        log.Poll();

        Assert.Equal(2, reads.Reads);
    }

    [Fact]
    public void AnUnreadTableOrNoPredictionsSayNothing()
    {
        Poll();
        reads.Flags = null;
        Poll();
        var empty = new StoryFlagLog(reads, PredictedSetters.Empty, () => field, events, () => now);
        reads.Flags = new byte[PlaythroughProbeLayout.StoryFlagBytes];
        empty.Poll();
        reads.Set(0x101, true);
        now += StoryFlagLog.PollMilliseconds;
        empty.Poll();

        Assert.Empty(heard);
    }

    [Fact]
    public void AChangeRightAfterTheLoadScreenSaysLoadAndGetsNoVerdict()
    {
        Poll();
        events.Raise(new PlaythroughEvent("battle", "Somebody"));
        events.Raise(new PlaythroughEvent("screen", "slots:load"));
        reads.Set(0x101, true);

        Poll();

        var e = Assert.Single(heard);
        Assert.Equal("load", Data(e, "last"));
        Assert.Null(Data(e, "verdict"));
        Assert.Null(Data(e, "row"));
    }

    [Fact]
    public void AnInteractionAfterTheLoadScreenEndsTheLoad()
    {
        Poll();
        events.Raise(new PlaythroughEvent("screen", "TitleChoice@ope@ui@app"));
        events.Raise(new PlaythroughEvent("evt", "e00_002_001"));
        reads.Set(0x101, true);

        Poll();

        var e = Assert.Single(heard);
        Assert.Equal("evt:e00_002_001", Data(e, "last"));
        Assert.Equal("field", Data(e, "verdict"));
    }

    [Fact]
    public void TheLoadScreensCauseExpires()
    {
        Poll();
        events.Raise(new PlaythroughEvent("screen", "slots:load"));
        now += StoryFlagLog.LoadWindowMilliseconds + 1;
        reads.Set(0x101, true);

        Poll();

        Assert.Equal("field", Data(Assert.Single(heard), "verdict"));
    }

    [Fact]
    public void ABurstOfSetsOrSeveralClearsTogetherIsALoadWithoutAScreen()
    {
        reads.Set(0x100, true);
        reads.Set(0x101, true);
        reads.Set(0x103, true);
        Poll();
        events.Raise(new PlaythroughEvent("talk", "Someone"));
        reads.Set(0x100, false);
        reads.Set(0x101, false);

        Poll();

        Assert.Equal(2, heard.Count);
        Assert.All(heard, e => Assert.Equal("load", Data(e, "last")));
        Assert.All(heard, e => Assert.Equal("0", Data(e, "on")));
    }

    [Fact]
    public void WatchedFlagsIncludeTheFilesAlsoSetFlags()
    {
        var predicted = PredictedSetters.Parse("""{"alsoSet":["0x300"],"rows":[]}""");

        Assert.Equal([0x300], predicted.Watched);
    }

    [Fact]
    public void TheShippedFileParses()
    {
        var predicted = PredictedSetters.Load(Path.Combine(Repo(), "data", "objectives"), problem => Assert.Fail(problem));

        Assert.Contains(0x2b2a, predicted.Watched);
        Assert.Equal(1, predicted.Ending(0x1168)?.Row);
        Assert.Equal("field", predicted.Verdict(0x1168, "f_0150_004"));
    }

    private static string Repo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "data", "objectives")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("no data/objectives above the tests");
    }
}
