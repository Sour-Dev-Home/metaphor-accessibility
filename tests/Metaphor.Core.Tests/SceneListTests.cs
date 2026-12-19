using System.Buffers.Binary;
using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The whole-game scene list and its coverage page (#1019). Scenes, flags and files are made up; the last test
/// checks the committed page against the committed list and cards.</summary>
[Trait("Category", "Unit")]
public sealed class SceneListTests
{
    private static readonly (int Chapter, int Start)[] Chapters = [(1, 0x1166), (2, 0x1174), (3, 0x1185)];
    private static readonly HashSet<int> Progress = [0x1166, 0x1170, 0x1174, 0x1180, 0x1185];

    private static SceneEventRef Event(string? field, int[] needs, int[] sets, params string[] scenes) =>
        new(field, needs, sets, scenes);

    private static byte[] Evt(int frames, int rate)
    {
        var bytes = new byte[0x100];
        "EVT\0"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x1c), frames);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x20), 0x000c0000 | rate);
        return bytes;
    }

    [Theory]
    [InlineData(0x1165, null)]
    [InlineData(0x1166, 1)]
    [InlineData(0x1173, 1)]
    [InlineData(0x1174, 2)]
    [InlineData(0x2000, 3)]
    public void AFlagBelongsToTheLastChapterThatStartedAtOrBelowIt(int flag, int? chapter) =>
        Assert.Equal(chapter, SceneListBuilder.ChapterOfFlag(flag, Chapters));

    [Fact]
    public void AnEventsChapterIsTheNewestProgressFlagItNeedsElseTheOldestItSets()
    {
        var chapters = SceneListBuilder.Chapters(
            [
                Event(null, [0x1166, 0x1174, 0x2900], [], "e90_001_001"),
                Event(null, [], [0x1185, 0x1180], "e90_002_001"),
                Event(null, [0x2900], [], "e90_003_001"),
            ],
            Progress, Chapters, ["e90_001_001", "e90_002_001", "e90_003_001"]);

        Assert.Equal((2, "flag"), chapters["e90_001_001"]);
        Assert.Equal((2, "flag"), chapters["e90_002_001"]);
        Assert.False(chapters.ContainsKey("e90_003_001"));
    }

    [Fact]
    public void ASceneTakesTheEarliestChapterOfTheEventsThatPlayIt()
    {
        var chapters = SceneListBuilder.Chapters(
            [Event(null, [0x1185], [], "e90_001_001"), Event(null, [0x1166], [], "e90_001_001")],
            Progress, Chapters, ["e90_001_001"]);

        Assert.Equal((1, "flag"), chapters["e90_001_001"]);
    }

    [Fact]
    public void AFlaglessSceneTakesItsFieldsChapterOnlyWhenTheFieldIsInOneChapter()
    {
        var chapters = SceneListBuilder.Chapters(
            [
                Event("f_9000_001", [0x1174], [], "q90_001_001"),
                Event("f_9000_001", [], [], "q90_002_001"),
                Event("f_9001_001", [0x1166], [], "q90_003_001"),
                Event("f_9001_001", [0x1185], [], "q90_004_001"),
                Event("f_9001_001", [], [], "q90_005_001"),
            ],
            Progress, Chapters, ["q90_001_001", "q90_002_001", "q90_003_001", "q90_004_001", "q90_005_001"]);

        Assert.Equal((2, "field"), chapters["q90_002_001"]);
        Assert.False(chapters.ContainsKey("q90_005_001"));
    }

    [Fact]
    public void AStorySceneBetweenTwoScenesOfOneChapterTakesItButNotBetweenTwoChapters()
    {
        var all = new[] { "e90_001_001", "e90_002_001", "e90_003_001", "e90_004_001", "e90_005_001", "e91_001_001", "e91_002_001" };
        var chapters = SceneListBuilder.Chapters(
            [
                Event(null, [0x1174], [], "e90_001_001"), Event(null, [0x1174], [], "e90_003_001"),
                Event(null, [0x1185], [], "e90_005_001"), Event(null, [0x1166], [], "e91_001_001"),
            ],
            Progress, Chapters, all);

        Assert.Equal((2, "series"), chapters["e90_002_001"]);
        Assert.False(chapters.ContainsKey("e90_004_001"));
        Assert.False(chapters.ContainsKey("e91_002_001"));
    }

    [Fact]
    public void TheListHoldsEveryEventAndMovieWithItsLengthMapsAndMovieFolder()
    {
        var files = new MemoryGameFiles(new Dictionary<string, byte[]>
        {
            ["COMMON/event/e90_001_001.EVT"] = Evt(365, 30),
            ["COMMON/event/daily/d90_001_001.EVT"] = Evt(45, 30),
            ["COMMON/movie/event/e90_002_001m.usm"] = [1],
            ["COMMON/movie/wipe/common_wipe_01.usm"] = [1],
            ["COMMON/event/readme.txt"] = [1],
            ["EN/message/event/e90_009_001.msg"] = [1],
        });

        var list = SceneListBuilder.Build(
            files, [Event("f_0001_002", [0x1174], [], "e90_001_001", "e90_002_001m")], Progress, Chapters,
            new Dictionary<string, int> { ["f_0001_002"] = 2 });

        Assert.Equal(["common_wipe_01", "d90_001_001", "e90_001_001", "e90_002_001m"], list.Select(e => e.Scene));
        var evt = list.Single(e => e.Scene == "e90_001_001");
        Assert.Equal(("event", 365, 30, 12.2), (evt.Kind, evt.Frames, evt.FrameRate, evt.Seconds));
        Assert.Equal((2, "flag", 2), (evt.Chapter, evt.ChapterBasis, evt.Maps.Single()));
        Assert.Equal(["f_0001_002"], evt.Fields);
        var movie = list.Single(e => e.Scene == "e90_002_001m");
        Assert.Equal(("movie", "event", 2, null), (movie.Kind, movie.Folder, movie.Chapter, movie.Seconds));
        Assert.Equal("wipe", list.Single(e => e.Scene == "common_wipe_01").Folder);
        Assert.Equal("common_wipe_01", list[0].Scene);
    }

    [Fact]
    public void TheListSurvivesItsJsonAndTheParsersRefuseOtherFiles()
    {
        var files = new MemoryGameFiles(new Dictionary<string, byte[]>
        {
            ["COMMON/event/e90_001_001.EVT"] = Evt(90, 30),
            ["COMMON/movie/event/e90_002_001m.usm"] = [1],
        });
        var list = SceneListBuilder.Build(files, [Event(null, [0x1166], [], "e90_001_001")], Progress, Chapters, new Dictionary<string, int>());

        var back = SceneListBuilder.ParseList(SceneListBuilder.ToJson(list))!;

        Assert.Equal(list.Select(e => (e.Scene, e.Kind, e.Folder, e.Series, e.Chapter, e.ChapterBasis, e.Frames, e.Seconds)),
            back.Select(e => (e.Scene, e.Kind, e.Folder, e.Series, e.Chapter, e.ChapterBasis, e.Frames, e.Seconds)));
        Assert.Null(SceneListBuilder.ParseList("[]"));
        Assert.Null(SceneListBuilder.ParseEvents("{}"));
        Assert.Null(SceneListBuilder.ParseChapters("{\"chapters\": 3}"));
        Assert.Null(SceneListBuilder.ParseFieldMaps("nope"));
    }

    [Fact]
    public void TheParsersReadStoryEventsChaptersAndMaps()
    {
        var parsed = SceneListBuilder.ParseEvents("""
            {"flags": {"0x1166": "SNR_PROGRESS_E01_START", "0x10": "OTHER"},
             "events": [{"field": "f_0001_001", "needs": ["0x1166"], "sets": [], "scenes": ["e90_001_001"]},
                        {"field": null, "needs": [], "sets": ["0x10"], "scenes": []}]}
            """)!.Value;
        var (events, progress) = parsed;

        Assert.Equal([0x1166], progress);
        Assert.Equal(("f_0001_001", 1), (events.Single().Field, events.Count));
        Assert.Equal([(1, 0x1166), (2, 0x1174)], SceneListBuilder.ParseChapters(
            """{"chapters": [{"chapter": 1, "starts": "0x1166"}, {"chapter": 2, "starts": "0x1174"}]}"""));
        Assert.Equal(7, SceneListBuilder.ParseFieldMaps(
            """{"maps": [{"map": 0, "field": null}, {"map": 7, "field": "f_0003_001"}]}""")!["f_0003_001"]);
    }

    private static List<SceneListEntry> Small() =>
    [
        new("e90_001_001", "event", null, "e90", 1, "flag", [], [], 300, 30, 10.0),
        new("e90_002_001", "event", null, "e90", null, null, [], [], 600, 30, 20.0),
        new("e90_003_001m", "movie", "event", "e90", 1, "flag", [], [], null, null, null),
        new("common_wipe_01", "movie", "wipe", "common", null, null, [], [], null, null, null),
    ];

    [Fact]
    public void ThePageCountsEventsAndMoviesApartPerChapterAndSeriesAndNamesStrayCards()
    {
        var page = SceneCoverageReport.Markdown(Small(), new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "E90_001_001", "x99_001_001" });

        Assert.Contains("| Event scenes (in-engine, `COMMON/event/*.EVT`) | 2 | 1 | 50% |", page);
        Assert.Contains("| Story movies (`COMMON/movie/event/*.usm`) | 1 | 0 | 0% |", page);
        Assert.Contains("| 1 | 1 | 0.2 | 1 | 1 | 0 | 0 |", page);
        Assert.Contains("| none found | 1 | 0.3 | 0 | 0 | 0 | 1 |", page);
        Assert.Contains("| `e90` | 2 | 1 | 2 | 1 |", page);
        Assert.Contains("1: `x99_001_001`", page);
        Assert.DoesNotContain('\r', page);
    }

    private static string TempRepository(out string root)
    {
        root = Path.Combine(Path.GetTempPath(), "scene-list-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, ".git"));
        Directory.CreateDirectory(Path.Combine(root, "docs"));
        Directory.CreateDirectory(Path.Combine(root, "data", "scenes"));
        File.WriteAllText(Path.Combine(root, "Metaphor.slnx"), "");
        File.WriteAllText(Path.Combine(root, "data", "scenes", "scene-list.json"), SceneListBuilder.ToJson(Small()));
        return root;
    }

    [Fact]
    public void TheCheckPassesOnAFreshPageAndFailsOnceTheListOrACardMovesOn()
    {
        var root = TempRepository(out _);
        try
        {
            string[] write = ["--scene-list", "data/scenes/scene-list.json", "--out", "docs/page.md"];
            string[] check = ["--scene-list", "data/scenes/scene-list.json", "--check", "docs/page.md"];
            var output = new StringWriter();
            var error = new StringWriter();
            Assert.Equal(1, SceneCoverageReportCommand.Run(check, root, output, error));
            Assert.Equal(0, SceneCoverageReportCommand.Run(write, root, output, error));
            Assert.Equal(0, SceneCoverageReportCommand.Run(check, root, output, error));

            var card = Path.Combine(root, "data", "scene-cards", "e90_002_001");
            Directory.CreateDirectory(card);
            File.WriteAllText(Path.Combine(card, "scene-card.json"), """{"entries": [{"type": "box", "brief": "A lamp."}]}""");
            error = new StringWriter();
            Assert.Equal(1, SceneCoverageReportCommand.Run(check, root, output, error));
            Assert.Contains("stale", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(0, SceneCoverageReportCommand.Run(write, root, output, error));
            Assert.Contains("| Event scenes (in-engine, `COMMON/event/*.EVT`) | 2 | 1 | 50% |", File.ReadAllText(Path.Combine(root, "docs", "page.md")));
            Assert.Equal(0, SceneCoverageReportCommand.Run(check, root, output, error));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheSceneListCommandRefusesAnOutsideOutAndABadStoryEventsFile()
    {
        var root = TempRepository(out _);
        try
        {
            File.WriteAllText(Path.Combine(root, "bad.json"), "{}");
            var error = new StringWriter();

            Assert.Equal(2, SceneListCommand.Run(["--story-events", "bad.json", "--out", "src/x.json"], _ => null, root, new StringWriter(), error));
            Assert.Contains("refused", error.ToString(), StringComparison.Ordinal);
            error = new StringWriter();
            Assert.Equal(2, SceneListCommand.Run(["--story-events", "bad.json", "--out", "data/x.json"], _ => null, root, new StringWriter(), error));
            Assert.Contains("story-events", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, SceneListCommand.Run(["--out", "data/x.json"], _ => null, root, new StringWriter(), new StringWriter()));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheCoveragePageWritesOnlyUnderDocsOrOut()
    {
        var root = TempRepository(out _);
        try
        {
            var error = new StringWriter();

            Assert.Equal(2, SceneCoverageReportCommand.Run(
                ["--scene-list", "data/scenes/scene-list.json", "--out", "src/page.md"], root, new StringWriter(), error));
            Assert.Contains("refused", error.ToString(), StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(root, "src", "page.md")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheCommittedCoveragePageIsWhatTheCommittedListAndCardsGive()
    {
        var root = RepositoryRoot();
        var list = SceneListBuilder.ParseList(File.ReadAllText(Path.Combine(root, "data", "scenes", "scene-list.json")));
        Assert.NotNull(list);
        var expected = SceneCoverageReport.Markdown(list, SceneCoverage.Described(Path.Combine(root, "data", "scene-cards")));

        var committed = File.ReadAllText(Path.Combine(root, "docs", "contributors", "reference", "scene-coverage.md")).ReplaceLineEndings("\n");

        Assert.True(committed == expected, "docs/contributors/reference/scene-coverage.md is stale: run scene-coverage --out on it (docs/contributors/how-to/build-the-script-table.md)");
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
