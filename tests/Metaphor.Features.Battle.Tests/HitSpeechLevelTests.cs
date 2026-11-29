using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>What a battle hit says (#664, <c>speech.battleHitSpeech</c>): the summary (today's), the number alone, or
/// both. The module's mapping from the level to the two switches on <see cref="HitLines"/> is the one under test.
/// Made-up records and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class HitSpeechLevelTests
{
    private const long Package = 0x5000;

    private readonly RecordingAnnouncer lines = new();
    private readonly List<(BattleSide Side, int Index, int Count)> cues = [];

    private (HitLines Hits, Func<HitSpeechLevel> Set) Hits(string? file)
    {
        var settings = ModSettings.Parse(file, SettingCatalogue.From([], [BattleChoices.HitSpeech]), _ => { });
        HitSpeechLevel Level() => (HitSpeechLevel)BattleChoices.HitSpeech.From(settings);
        var hits = new HitLines(lines, new ManualTime(), _ => null)
        {
            ListOn = () => true,
            NumbersOnly = () => Level() == HitSpeechLevel.Numbers,
            PlaceSound = () => Level() != HitSpeechLevel.Summary,
            SlotCue = (side, index, count) => cues.Add((side, index, count)),
        };
        hits.Enemies(Package, [0xA0, 0xB0]);
        return (hits, Level);
    }

    private static string File(string level) => $$"""{ "speech": { "battleHitSpeech": "{{level}}" } }""";

    [Fact]
    public void WithoutTheSettingTheHitSaysTheTargetAndTheNumberWithNoPlacedSound()
    {
        var (hits, level) = Hits(null);

        hits.Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(HitSpeechLevel.Summary, level());
        Assert.Equal(["Second enemy, 52"], lines.Said.Select(said => said.Text));
        Assert.Empty(cues);
    }

    [Fact]
    public void NumbersSaysTheNumberAloneWithThePlacedSound()
    {
        var (hits, _) = Hits(File("numbers"));

        hits.Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(["52"], lines.Said.Select(said => said.Text));
        Assert.Equal([(BattleSide.Enemy, 1, 2)], cues);
    }

    [Fact]
    public void BothSaysTheTargetAndTheNumberWithThePlacedSound()
    {
        var (hits, _) = Hits(File("both"));

        hits.Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(["Second enemy, 52"], lines.Said.Select(said => said.Text));
        Assert.Equal([(BattleSide.Enemy, 1, 2)], cues);
    }
}
