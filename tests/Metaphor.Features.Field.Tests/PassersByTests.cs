using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The nearby list leaves out people the game never lets the player talk to (#1405) while
/// <see cref="FieldFeature.HidePassersBy"/> is on. Made-up positions and ids only.</summary>
[Trait("Category", "Unit")]
public sealed class PassersByTests
{
    private const int KeyN = 0x4E;
    private const string Hide = """{ "field": { "hidePassersBy": true, "compass": false } }""";

    private readonly RecordingAnnouncer announcer = new();
    private readonly NavField field = new();
    private readonly long now = 1000;

    // A talk=0 passer-by of a kind the game never prompts (2), a talk=1 person, and one of a kind that may be talkable.
    private static readonly FieldUnit PasserBy = new(FieldKind.Person, 0, 0, 300, "Walker", Id: "npc-2-17");
    private static readonly FieldUnit Talker = new(FieldKind.Person, 0, 0, 100, "Testa", Id: "npc-0-3", TalkPrompt: true);
    private static readonly FieldUnit MaybeTalker = new(FieldKind.Person, 0, 0, 500, "Gaia", Id: "npc-0-4");

    private string List(string json, params FieldUnit[] units)
    {
        var settings = ModSettings.Parse(json, SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        var controls = new FieldControls(
            () => FieldBindings.Default, feature => settings.IsOn(feature), field,
            new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer,
            new RecordingCues(), () => now);
        field.Units = units;
        controls.Keys([KeyN]);
        controls.Keys([]);
        return announcer.Said[^1].Text;
    }

    [Fact]
    public void APasserByIsLeftOutWhileTheSettingIsOn() =>
        Assert.Equal("1 nearby. Testa, 1 step ahead", List(Hide, PasserBy, Talker));

    [Fact]
    public void OffPassersByAreListedAgain() =>
        Assert.Equal("2 nearby. Testa, 1 step ahead. Walker, 3 steps ahead",
            List("""{ "field": { "hidePassersBy": false, "compass": false } }""", PasserBy, Talker));

    [Theory]
    [InlineData("npc-3-1")]
    [InlineData("npc-4-1")]
    [InlineData("npc-7-1")]
    public void EveryKindTheGameNeverPromptsIsAPasserBy(string id) =>
        Assert.True(PassersBy.Is(PasserBy with { Id = id }));

    [Fact]
    public void SomeoneOfATalkableKindStaysListedWithoutThePrompt() =>
        Assert.Equal("2 nearby. Testa, 1 step ahead. Gaia, 5 steps ahead", List(Hide, Talker, MaybeTalker));

    [Fact]
    public void AnUnknownKindStaysListed() => Assert.False(PassersBy.Is(PasserBy with { Id = null }));

    [Fact]
    public void AThingToExamineIsNoPasserBy() => Assert.False(PassersBy.Is(PasserBy with { CheckPrompt = true }));
}
