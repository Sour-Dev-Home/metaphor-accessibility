using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>A row's needs from its description's "Needs `x`." (#1174): each of an "and" list, either of an "or" list, a
/// <c>group.name</c> path, and no need from a sentence that goes on after the keys.</summary>
[Trait("Category", "Unit")]
public sealed class SettingNeedTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.Of<SampleFeature>();

    private static IReadOnlyList<SettingNeed> Of(string description) => SettingNeed.Of(description, "speech", Catalogue);

    private static ModSettings Settings(string json) => ModSettings.Parse(json, Catalogue, _ => { });

    [Fact]
    public void AnAndListIsOneNeedEach() =>
        Assert.Equal(["Dialogue", "Menus"], Of("Says it. Needs `dialogue` and `menus`.").Select(need => need.Spoken));

    [Fact]
    public void AnOrListIsOneNeedMetByEither()
    {
        var need = Assert.Single(Of("Says it. Needs `dialogue` or `menus`."));

        Assert.Equal("Dialogue or Menus", need.Spoken);
        Assert.True(need.Met(Settings("""{ "speech": { "dialogue": false } }""")));
        Assert.False(need.Met(Settings("""{ "speech": { "dialogue": false, "menus": false } }""")));
    }

    // #1201: "Needs `x` off." is met while x is off, and the menu says "needs Dialogue off" while it is on.
    [Fact]
    public void AnOffNeedIsMetWhileTheSettingIsOffAndSaidWithOff()
    {
        var need = Assert.Single(Of("Says it. Needs `dialogue` off."));
        var row = new ToggleSetting("Speech", "Row", "", ["speech", "row"], _ => true) { Needs = [need] };

        Assert.True(need.Off);
        Assert.True(need.Met(Settings("""{ "speech": { "dialogue": false } }""")));
        Assert.False(need.Met(Settings("{}")));
        Assert.Equal("needs Dialogue off", SettingNeed.Unmet(row, Settings("{}")));
        Assert.Null(SettingNeed.Unmet(row, Settings("""{ "speech": { "dialogue": false } }""")));
    }

    [Fact]
    public void APathNamesAFeatureInAnotherGroup() =>
        Assert.Equal("Nearby list", Assert.Single(Of("Needs `field.nearby`.")).Spoken);

    [Theory]
    [InlineData("Needs `dialogue` on for the pings; without it the tones step.")]
    [InlineData("Needs a controller connected.")]
    [InlineData("Needs `nothing`.")]
    public void ASofterNoteOrAnUnknownKeyIsNoNeed(string description) => Assert.Empty(Of(description));
}
