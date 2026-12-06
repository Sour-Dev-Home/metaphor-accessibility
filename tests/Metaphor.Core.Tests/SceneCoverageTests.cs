using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The description coverage report (#1019): scenes in the game data against scenes described, per chapter.
/// Scene ids and card text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class SceneCoverageTests
{
    private const string Index = """
        {"generatedBy": "x", "scenes": [{"scene": "e90_001_001", "evt": true}, {"scene": "e90_002_001", "evt": false},
          {"scene": "e90_003_001", "evt": true}, {"scene": "e90_001_001"}, {"order": 4}]}
        """;

    [Fact]
    public void TheReportCountsEachChapterAndListsWhatIsLeft()
    {
        var described = new HashSet<string>(["E90_001_001", "e91_001_001"], StringComparer.OrdinalIgnoreCase);

        var report = SceneCoverage.Report(
            [new ChapterScenes("1", SceneCoverage.ParseIndex(Index)!), new ChapterScenes("2", [])], described);

        Assert.Equal(
            "chapter 1: 3 scenes in the game data, 1 described (33%)\n" +
            "  not described: e90_002_001 e90_003_001\n" +
            "chapter 2: 0 scenes in the game data, 0 described (0%)\n" +
            "described, in no chapter's index: 1: e91_001_001\n",
            report.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("data/scenes/chapter1-scenes.json", "1")]
    [InlineData("chapter12-scenes.json", "12")]
    [InlineData("prologue.json", "prologue")]
    public void TheChapterComesFromTheIndexFileName(string path, string chapter) =>
        Assert.Equal(chapter, SceneCoverage.ChapterOf(path));

    [Theory]
    [InlineData("""{"scene": "e90_001_001", "entries": [{"type": "box", "brief": "A lamp."}]}""", "e90_001_001")]
    [InlineData("""{"entries": [{"type": "recap", "full": "Rides off."}]}""", "folder")]
    [InlineData("""{"scene": "e90_001_001", "entries": [{"type": "box", "brief": " "}]}""", null)]
    [InlineData("""{"scene": "e90_001_001", "entries": [{"brief": "No type, so the mod drops it."}]}""", null)]
    [InlineData("""{"scene": " ", "entries": [{"type": "card", "brief": "A cliff."}]}""", "folder")]
    [InlineData("""{"scene": "e90_001_001"}""", null)]
    [InlineData("not json", null)]
    public void ACardCountsOnlyWithText(string json, string? scene) =>
        Assert.Equal(scene, SceneCoverage.CardScene(json, "folder"));

    [Fact]
    public void TheCommandReadsTheIndexAndTheCardsFolder()
    {
        var temp = Directory.CreateTempSubdirectory("scene-coverage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(temp, "chapter1-scenes.json"), Index);
            var card = Directory.CreateDirectory(Path.Combine(temp, "cards", "e90_003_001")).FullName;
            File.WriteAllText(Path.Combine(card, "scene-card.json"), """{"entries": [{"type": "box", "brief": "Rain."}]}""");
            var output = new StringWriter();
            var error = new StringWriter();

            var code = SceneCoverageCommand.Run(["--index", "chapter1-scenes.json", "--cards", "cards"], temp, output, error);

            Assert.Equal((0, ""), (code, error.ToString()));
            Assert.StartsWith("chapter 1: 3 scenes in the game data, 1 described (33%)", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Theory]
    [InlineData("--cards cards")]
    [InlineData("--index missing.json --cards cards")]
    [InlineData("--index a.json --cards x --cards y")]
    [InlineData("--index")]
    public void ABadCommandLineIsAUsageError(string args) =>
        Assert.Equal(2, SceneCoverageCommand.Run(args.Split(' '), Path.GetTempPath(), TextWriter.Null, TextWriter.Null));
}
