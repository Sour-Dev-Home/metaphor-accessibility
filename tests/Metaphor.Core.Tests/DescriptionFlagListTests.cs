using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The command that lists a report log's scene description flags (#2494). Scenes and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class DescriptionFlagListTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("description flags ").FullName;
    private readonly StringWriter output = new() { NewLine = "\n" };
    private readonly StringWriter error = new() { NewLine = "\n" };

    public void Dispose() => Directory.Delete(root, recursive: true);

    private int Run(string log, params string[] more)
    {
        File.WriteAllText(Path.Combine(root, "report-log.txt"), log);
        return DescriptionFlagsCommand.Run(["--log", "report-log.txt", .. more], root, output, error);
    }

    private void Card(string scene, string json)
    {
        var folder = Path.Combine(root, "cards", scene);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "scene-card.json"), json);
    }

    [Fact]
    public void EachFlagIsListedWithItsPlaceItsTimeItsLastKindAndTheCardsText()
    {
        Card("e90_002_001m", """
            {"kind": "movie", "entries": [
              {"id": "silent:1", "type": "cue", "at": 4, "brief": "A gull lands."},
              {"id": "silent:2", "type": "cue", "at": 12.5, "brief": "A gull leaves."}]}
            """);
        Card("e90_001_001", """
            {"kind": "evt", "entries": [
              {"id": "orientation", "type": "orientation", "brief": "Dusk."},
              {"id": "box:2", "type": "box", "label": "MES_e90_001_001_002", "brief": "A lamp."}]}
            """);
        const string Box = "description-flag scene=e90_001_001 anchor=box:MES_e90_001_001_002:1";
        var exit = Run(
            $"""
            10 ms request kind=0 label=MES_e90_001_001_002
            20 ms description-flag scene=e90_002_001m anchor=cue entry=silent:2 at=12.5 kind=too-long
            21 ms description-flag scene=e90_002_001m anchor=cue entry=silent:2 at=12.5 kind=wrong
            30 ms {Box} kind=too-early
            40 ms description-flag scene=e90_001_001 anchor=orientation,box:x entry=orientation,box:2 kind=missing
            50 ms {Box} entry=box:2 kind=cleared
            60 ms description-flag scene=e90_002_001m anchor=cue kind=too-late
            70 ms description-flag scene=e90_009_001 anchor=card entry=card kind=too-late
            80 ms description-flag scene=e90_002_001m anchor=recap entry=recap kind=wrong
            90 ms description-flag scene=../x anchor=card kind=wrong
            """,
            "--cards", "cards");

        Assert.Equal(0, exit);
        Assert.Equal(
            """
            e90_002_001m  silent:2  at 12.5 s  wrong
              A gull leaves.
            e90_001_001  box:MES_e90_001_001_002:1  too-early
              A lamp.
            e90_001_001  orientation  missing
              Dusk.
            e90_002_001m  cue  too-late
              (one of 2 entries; this log doesn't say which)
            e90_009_001  card  too-late
              (no card for this scene in the cards folder)
            e90_002_001m  recap  wrong
              (the card has no such entry now)
            6 flagged, 1 cleared

            """.ReplaceLineEndings("\n"),
            output.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ALogWithNoFlagsSaysSoAndBadUseIsRefusedWithoutAPath()
    {
        Card("e90_001_001", "{ broken");
        Assert.Equal(0, Run("10 ms request kind=0 label=x_y\n", "--cards", "cards"));
        Assert.Equal("0 flagged, 0 cleared\n", output.ToString().ReplaceLineEndings("\n"));
        Assert.Contains("card left out: e90_001_001/scene-card.json", error.ToString(), StringComparison.Ordinal);

        Assert.Equal(2, Run("", "--cards", "missing"));
        Assert.Equal(2, Run("", "--cards"));
        Assert.Equal(2, DescriptionFlagsCommand.Run([], root, output, error));
        Assert.Equal(2, DescriptionFlagsCommand.Run(["--log", "missing.txt"], root, output, error));
        Assert.DoesNotContain(root, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
