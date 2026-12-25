using Metaphor.ScriptTable;

namespace Metaphor.Core.Tests;

/// <summary>The scene card import (#2493): an exported card trimmed to what the mod ships. Scene ids and text are made
/// up.</summary>
[Trait("Category", "Unit")]
public sealed class SceneCardImportTests
{
    private const string Export = """
        {"schema": "scene-card-v2", "scene": "e90_001_001", "kind": "movie", "firstLineAt": 3.5, "entries": [
          {"type": "cue", "after": "e90_001_001:2", "shot_at": 7.1, "at": 12.030, "silence_after": 0.4, "id": "silent:1",
           "seq": 1, "brief": "The miller's lamp – out.", "full": "Longer.", "importance": "essential"},
          {"id": "recap", "type": "recap", "event": "e90_001_001", "order": 1, "label": "MES_e90_001_001_002",
           "occurrence": 2, "seq": 2, "room": 4.5, "fits_chars": 61, "importance": "detail", "brief": " ", "full": "Only full."}]}
        """;

    [Fact]
    public void OnlyWhatTheModReadsAndTheIdsAreKeptAsWritten() =>
        Assert.Equal(
            """
            {
              "schema": "scene-card-v2",
              "scene": "e90_001_001",
              "kind": "movie",
              "entries": [
                {
                  "id": "silent:1",
                  "type": "cue",
                  "seq": 1,
                  "at": 12.030,
                  "importance": "essential",
                  "brief": "The miller's lamp – out."
                },
                {
                  "id": "recap",
                  "type": "recap",
                  "seq": 2,
                  "label": "MES_e90_001_001_002",
                  "occurrence": 2,
                  "importance": "detail",
                  "full": "Only full."
                }
              ]
            }

            """.ReplaceLineEndings("\n"),
            Trim(Export));

    // #2495: the mod says a summary as its scene opens only when the card gives the silence there.
    [Fact]
    public void ASummaryKeepsItsRoom() =>
        Assert.Contains("\"room\": 13.70", Trim("""
            {"schema": "scene-card-v2", "scene": "e90_001_001", "kind": "evt", "entries": [
              {"id": "orientation", "type": "orientation", "room": 13.70, "fits_chars": 200, "brief": "Dusk."}]}
            """), StringComparison.Ordinal);

    [Fact]
    public void ATrimmedCardTrimsToItself()
    {
        var once = Trim(Export);

        Assert.Equal(once, Trim(once));
    }

    [Theory]
    [InlineData("{ not json", "isn't JSON")]
    [InlineData("[]", "isn't a JSON object")]
    [InlineData("""{"schema": "scene-card-v1", "scene": "x", "kind": "evt", "entries": [{}]}""", "schema")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "y", "kind": "evt", "entries": [{}]}""", "folder's name")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "play", "entries": [{}]}""", "kind")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": []}""", "no entries")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [{"type": "box", "brief": "A."}]}""", "entry 1 has no id")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [{"id": "1", "brief": "A."}]}""", "entry 1 has no type")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [{"id": "1", "type": "orientation"}]}""", "entry 1 has no brief")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [{"id": "1", "type": "box", "brief": "A."}]}""", "entry 1 is a box with no label")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "movie", "entries": [{"id": "1", "type": "cue", "brief": "A."}]}""", "entry 1 is a cue with no time")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "movie", "entries": [{"id": "1", "type": "cue", "at": "5", "brief": "A."}]}""", "entry 1 is a cue with no time")]
    [InlineData("""{"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [{"id": "1", "type": "cue", "at": 5, "brief": "A."}]}""", "no entry the mod plays")]
    public void ACardTheModCouldNotPlayInFullIsRefused(string json, string reason) =>
        Assert.Contains(reason, Assert.Throws<FormatException>(() => SceneCardImport.Trim(json, "x", _ => { })).Message, StringComparison.Ordinal);

    [Fact]
    public void AnEntryOfATypeTheModNeverSaysIsLeftOutAndNamed()
    {
        var leftOut = new List<string>();

        var card = SceneCardImport.Trim(
            """
            {"schema": "scene-card-v2", "scene": "x", "kind": "evt", "entries": [
              {"id": "orientation", "type": "orientation", "brief": "A mill."}, {"id": "silent:1", "type": "silent", "brief": "Rain."}]}
            """, "x", leftOut.Add);

        Assert.Equal(["silent:1 (silent)"], leftOut);
        Assert.Contains("A mill.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Rain.", card, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandReplacesTheExportedScenesAndKeepsTheOthers()
    {
        var root = TempRepository();
        try
        {
            Write(root, "export/e90_001_001", Export);
            Write(root, "data/scene-cards/e90_001_001", "old");
            Write(root, "data/scene-cards/e90_002_001", "kept");

            Assert.Equal(0, SceneCardImportCommand.Run(["--from", "export"], root, new StringWriter(), new StringWriter()));

            Assert.Equal(Trim(Export), Read(root, "data/scene-cards/e90_001_001"));
            Assert.Equal("kept", Read(root, "data/scene-cards/e90_002_001"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OneBadCardAndNothingIsWritten()
    {
        var root = TempRepository();
        try
        {
            Write(root, "export/e90_001_001", Export);
            Write(root, "export/e90_002_001", "{ not json");
            var error = new StringWriter();

            Assert.Equal(1, SceneCardImportCommand.Run(["--from", "export"], root, new StringWriter(), error));

            Assert.Contains("e90_002_001: it isn't JSON", error.ToString(), StringComparison.Ordinal);
            Assert.False(Directory.Exists(Path.Combine(root, "data")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("src/cards")]
    [InlineData("data/../../cards")]
    [InlineData("data")]
    public void CardsAreWrittenOnlyUnderDataOrOut(string target)
    {
        var root = TempRepository();
        try
        {
            Write(root, "export/e90_001_001", Export);
            var error = new StringWriter();

            Assert.Equal(2, SceneCardImportCommand.Run(["--from", "export", "--out", target], root, new StringWriter(), error));
            Assert.Contains("refused", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string Trim(string json) => SceneCardImport.Trim(json, "e90_001_001", _ => { });

    private static string TempRepository()
    {
        var root = Directory.CreateTempSubdirectory("card-import-").FullName;
        Directory.CreateDirectory(Path.Combine(root, ".git"));
        File.WriteAllText(Path.Combine(root, "Metaphor.slnx"), "");
        return root;
    }

    private static void Write(string root, string scene, string text)
    {
        Directory.CreateDirectory(Path.Combine(root, scene));
        File.WriteAllText(Path.Combine(root, scene, "scene-card.json"), text);
    }

    private static string Read(string root, string scene) => File.ReadAllText(Path.Combine(root, scene, "scene-card.json"));
}
