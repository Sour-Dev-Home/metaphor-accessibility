using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>A card changed on disk is used the next time its scene starts (#2494), and a broken one keeps the last good
/// card and is said once. Scenes and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class SceneCardFilesTests : IDisposable
{
    private const string Scene = "e90_001_001";
    private readonly string root = Directory.CreateTempSubdirectory("scene card files ü ").FullName;
    private string folder;
    private readonly List<string> problems = [];
    private DateTime written = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public SceneCardFilesTests() => folder = root;

    public void Dispose() => Directory.Delete(root, recursive: true);

    private static string Card(string text, string scene = Scene) =>
        $$"""{"scene": "{{scene}}", "entries": [{"type": "orientation", "brief": "{{text}}"}]}""";

    private string FileOf(string scene = Scene) => Path.Combine(folder, scene, SceneCards.FileName);

    // Each write gets its own time, since two in one test may land in the same tick of the disk's clock.
    private void Write(string json, string scene = Scene)
    {
        Directory.CreateDirectory(Path.Combine(folder, scene));
        File.WriteAllText(FileOf(scene), json);
        File.SetLastWriteTimeUtc(FileOf(scene), written = written.AddMinutes(1));
    }

    private static void Start(SceneCardFiles files, string scene = Scene) =>
        files.Observe(new MessageFileCompiled($"EN/message/event/{scene}.msg", 1, ""));

    private static string? Text(SceneCardFiles files, string scene = Scene) =>
        files.Cards.GetValueOrDefault(scene)?.Orientation?.Text;

    [Fact]
    public void AnEditedCardIsReadWhenItsSceneStartsAndNotBefore()
    {
        Write(Card("One."));
        var files = new SceneCardFiles(folder, problems.Add);
        var playing = files.Cards[Scene];
        Write(Card("Two."));

        files.Observe(new MessageFileCompiled("EN/message/system/e90_001_001.msg", 1, ""));
        Start(files, "e90_002_001");
        Assert.Equal("One.", Text(files));
        Start(files);
        Assert.Equal("Two.", Text(files));
        Assert.Equal("One.", playing.Orientation!.Text);
        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("""{"scene": "e90_001_001", "entries": [{"type": "orie""")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("""{"scene": "e90_001_001", "entries": []}""")]
    [InlineData("""{"scene": "e90_002_001", "entries": [{"type": "orientation", "brief": "Elsewhere."}]}""")]
    [InlineData("""{"entries": [{"type": "orientation", "brief": "Odd.", "seq": "first"}]}""")]
    [InlineData("""{"entries": [{"type": "box", "label": "x", "brief": "Odd.", "occurrence": "second"}]}""")]
    public void ABrokenCardKeepsTheLastGoodOneAndIsSaidOnceUntilItChanges(string broken)
    {
        Write(Card("One."));
        var files = new SceneCardFiles(folder, problems.Add);
        Write(broken);
        Start(files);
        Start(files);

        Assert.Equal("One.", Text(files));
        Assert.StartsWith($"{Scene}/{SceneCards.FileName}: ", Assert.Single(problems), StringComparison.Ordinal);
        Assert.DoesNotContain(folder, problems[0], StringComparison.OrdinalIgnoreCase);

        Write(broken);
        Start(files);
        Assert.Equal(2, problems.Count);
        Write(Card("Three."));
        Start(files);
        Assert.Equal("Three.", Text(files));
        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void AFileHeldOpenIsSaidOnceAndReadOnceItIsFree()
    {
        var held = false;
        Write(Card("One."));
        var files = new SceneCardFiles(
            folder, problems.Add,
            file => held ? throw new IOException($"The process cannot access the file '{file}'.") : File.ReadAllText(file));
        Write(Card("Two."));
        held = true;
        Start(files);
        Start(files);
        Assert.Equal("One.", Text(files));
        Assert.DoesNotContain(folder, Assert.Single(problems), StringComparison.OrdinalIgnoreCase);

        held = false;
        Start(files);
        Assert.Equal("Two.", Text(files));
    }

    [Fact]
    public void AFileThatIsBrokenOnceItIsFreeIsSaidForThatToo()
    {
        var held = true;
        Write("{ not json");
        var files = new SceneCardFiles(folder, problems.Add, file => held ? throw new IOException() : File.ReadAllText(file));
        held = false;
        Start(files);
        Start(files);
        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void AFieldOfTheWrongKindAtStartUpLeavesOutOnlyItsOwnCard()
    {
        Write("""{"entries": [{"type": "orientation", "brief": "Odd.", "seq": "first"}]}""");
        Write(Card("Fine.", "e90_002_001"), "e90_002_001");
        var files = new SceneCardFiles(folder, problems.Add);
        Assert.Null(Text(files));
        Assert.Equal("Fine.", Text(files, "e90_002_001"));
        Assert.Single(problems);
    }

    // An editor's or a player's backup of a scene's folder.
    [Fact]
    public void ACopyOfAScenesFolderDoesNotTakeItsPlace()
    {
        Write(Card("One."));
        var copy = Path.Combine(folder, $"{Scene} - Copy");
        Directory.CreateDirectory(copy);
        File.WriteAllText(Path.Combine(copy, SceneCards.FileName), Card("Old."));
        var files = new SceneCardFiles(folder, problems.Add);
        Assert.Equal("One.", Text(files));
        Assert.Single(problems);

        Write(Card("Two."));
        Start(files);
        Assert.Equal("Two.", Text(files));
    }

    [Fact]
    public void ANewCardIsFoundByItsScenesNameAndADeletedOneStays()
    {
        folder = Path.Combine(root, "cards"); // Not there at start-up.
        var files = new SceneCardFiles(folder, problems.Add);
        Start(files);
        Assert.Null(Text(files));
        Write(Card("New."));
        Start(files);
        Assert.Equal("New.", Text(files));
        File.Delete(FileOf());
        Start(files);
        Assert.Equal("New.", Text(files));
    }

    [Fact]
    public void ACardBrokenAtStartUpIsSaidOnceAndReadOnceFixed()
    {
        Write("{ not json");
        var files = new SceneCardFiles(folder, problems.Add);
        Start(files);
        Assert.Single(problems);
        Write(Card("Fixed."));
        Start(files);
        Assert.Equal("Fixed.", Text(files));
    }
}
