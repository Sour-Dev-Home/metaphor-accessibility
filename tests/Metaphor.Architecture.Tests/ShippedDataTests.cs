namespace Metaphor.Architecture.Tests;

/// <summary>What the hook layer's build carries besides assemblies. MSBuild copies a referenced project's output files
/// into this test folder too, so a file missing here is missing from the mod's build output.</summary>
[Trait("Category", "Unit")]
public sealed class ShippedDataTests
{
    // #2493: the mod reads them from data/scene-cards/<scene>/scene-card.json in its own folder.
    [Fact]
    public void TheBuildCarriesEverySceneCardInItsSceneFolder()
    {
        var source = Path.Combine(ScannedTests.RepositoryRoot(), "data", "scene-cards");
        var built = Path.Combine(AppContext.BaseDirectory, "data", "scene-cards");
        var cards = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(source, file)).Order(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(cards);
        Assert.All(cards, card =>
        {
            Assert.True(File.Exists(Path.Combine(built, card)), $"{card} isn't in the build output");
            Assert.Equal(File.ReadAllBytes(Path.Combine(source, card)), File.ReadAllBytes(Path.Combine(built, card)));
        });
    }
}
