using System.Text.Json;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The scene cards the mod ships (#2493), as the mod loads them: every one is there and readable,
/// and holds no pipeline field.</summary>
[Trait("Category", "Unit")]
public sealed class ShippedSceneCardsTests
{
    private static readonly string[] Fields = ["id", "type", "seq", "label", "occurrence", "at", "importance", "brief", "full",
        "room"];

    private static readonly string Folder = Path.Combine(RepositoryRoot(), "data", "scene-cards");

    public static TheoryData<string, SceneKind> Shipped => new()
    {
        { "e01_001_001", SceneKind.Movie },
        { "e01_002_001", SceneKind.Movie },
        { "e01_004_001", SceneKind.Event },
        { "e01_004_002m", SceneKind.Event },
        { "e01_005_001", SceneKind.Movie },
        { "e01_006_001", SceneKind.Movie },
        { "e01_007_001", SceneKind.Event },
        { "e01_008_001", SceneKind.Event },
        { "e02_001_001m", SceneKind.Event },
        { "e02_002_001", SceneKind.Event },
        { "e02_002_002m", SceneKind.Event },
        { "e02_003_001", SceneKind.Event },
        { "e02_004_001", SceneKind.Event },
        { "e02_005_001", SceneKind.Event },
        { "e02_006_001", SceneKind.Event },
    };

    [Theory]
    [MemberData(nameof(Shipped))]
    public void EachShippedCardLoadsWithEveryEntryPlayable(string scene, SceneKind kind)
    {
        var problems = new List<string>();

        var cards = SceneCards.Load(Folder, problems.Add);

        Assert.Empty(problems);
        Assert.True(cards.TryGetValue(scene, out var card), $"data/scene-cards/{scene} is missing");
        Assert.Equal(kind, card.Kind);
        using var document = Document(scene);
        Assert.Equal(document.RootElement.GetProperty("entries").GetArrayLength(), card.Entries.Count);
        Assert.NotNull(kind == SceneKind.Movie ? card.Recap : card.Orientation);
        // Without its room a silent opening is never described (#2495).
        Assert.True(kind == SceneKind.Movie || card.Orientation?.Room > 0, $"{scene}'s summary has no room");
        // The types the mod plays for the kind (ADR 0027); a cue is found by its time and a box by its line.
        Assert.All(card.Entries, entry => Assert.True(
            kind == SceneKind.Movie ? entry.Type is "card" or "recap" || (entry.Type == "cue" && entry.At is not null)
                : entry.Type == "orientation" || (entry.Type == "box" && entry.Label is not null),
            $"{scene} has an entry the mod never says, of type {entry.Type}"));
    }

    // A card copied by hand from the export carries the pipeline's own fields; scene-cards --from drops them.
    [Fact]
    public void EveryShippedCardHoldsOnlyWhatTheModReadsAndTheIds() =>
        Assert.All(Directory.EnumerateDirectories(Folder).Select(folder => Path.GetFileName(folder)), scene =>
        {
            using var document = Document(scene);
            Assert.Equal(["schema", "scene", "kind", "entries"], document.RootElement.EnumerateObject().Select(field => field.Name));
            Assert.All(document.RootElement.GetProperty("entries").EnumerateArray(), entry =>
            {
                var names = entry.EnumerateObject().Select(field => field.Name).ToList();
                Assert.Empty(names.Except(Fields));
                Assert.Single(names, name => name is "brief" or "full");
            });
        });

    private static JsonDocument Document(string scene) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, scene, SceneCards.FileName)));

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
