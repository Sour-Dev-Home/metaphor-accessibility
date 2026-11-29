using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>What a battle hit says (#664, <c>speech.battleHitSpeech</c>): the summary (today's), the number alone, or
/// both. "numbers" and "both" are Testing: only with <c>battleHitNumbers</c> on do they act and appear in the settings
/// menu; with it off they act as "summary" (the maintainer's call of 2026-11-29). Made-up records and numbers only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class HitSpeechLevelTests
{
    private const long Package = 0x5000;

    private static readonly SettingCatalogue Catalogue =
        SettingCatalogue.From([BattleFeature.BattleHitNumbers], [BattleChoices.HitSpeech]);

    private readonly RecordingAnnouncer lines = new();
    private readonly List<(BattleSide Side, int Index, int Count)> cues = [];

    private static ModSettings Read(string? file) => ModSettings.Parse(file, Catalogue, _ => { });

    private HitLines Hits(ModSettings settings)
    {
        var hits = new HitLines(lines, new ManualTime(), _ => null)
        {
            ListOn = () => true,
            NumbersOnly = () => BattleChoices.Level(settings) == HitSpeechLevel.Numbers,
            PlaceSound = () => BattleChoices.Level(settings) != HitSpeechLevel.Summary,
            SlotCue = (side, index, count) => cues.Add((side, index, count)),
        };
        hits.Enemies(Package, [0xA0, 0xB0]);
        return hits;
    }

    private static string File(string level, bool numbersOn) =>
        $$"""{ "speech": { "battleHitSpeech": "{{level}}", "battleHitNumbers": {{(numbersOn ? "true" : "false")}} } }""";

    private static ChoiceSetting Row() => PlayerSettings.Rows(Catalogue, [], null).OfType<ChoiceSetting>()
        .Single(row => row.Spoken == "Battle hit detail");

    [Fact]
    public void WithoutTheSettingTheHitSaysTheTargetAndTheNumberWithNoPlacedSound()
    {
        var settings = Read(null);

        Hits(settings).Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(HitSpeechLevel.Summary, BattleChoices.Level(settings));
        Assert.Equal(["Second enemy, 52"], lines.Said.Select(said => said.Text));
        Assert.Empty(cues);
    }

    [Theory]
    [InlineData("numbers")]
    [InlineData("both")]
    public void WithBattleHitNumbersOffNumbersAndBothSpeakExactlyTheSummaryAndPlayNoPlacedSound(string level)
    {
        var settings = Read(File(level, numbersOn: false));

        Hits(settings).Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(HitSpeechLevel.Summary, BattleChoices.Level(settings));
        Assert.Equal(["Second enemy, 52"], lines.Said.Select(said => said.Text));
        Assert.Empty(cues);
    }

    [Fact]
    public void WithBattleHitNumbersOnNumbersSaysTheNumberAloneWithThePlacedSound()
    {
        var settings = Read(File("numbers", numbersOn: true));

        Hits(settings).Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(["52"], lines.Said.Select(said => said.Text));
        Assert.Equal([(BattleSide.Enemy, 1, 2)], cues);
    }

    [Fact]
    public void WithBattleHitNumbersOnBothSaysTheTargetAndTheNumberWithThePlacedSound()
    {
        var settings = Read(File("both", numbersOn: true));

        Hits(settings).Observe(new BattleHit(0xB0, -52, 900, 1, BattleSide.Enemy));

        Assert.Equal(["Second enemy, 52"], lines.Said.Select(said => said.Text));
        Assert.Equal([(BattleSide.Enemy, 1, 2)], cues);
    }

    [Fact]
    public void WithBattleHitNumbersOffTheSettingsMenuOffersOnlySummary()
    {
        var settings = Read(File("both", numbersOn: false));
        var row = Row();

        Assert.Equal("summary", row.Value(settings));
        Assert.Null(row.Change(settings, 1));
        Assert.Equal("\"summary\"", row.Activate(settings)?.Json);
    }

    [Fact]
    public void WithBattleHitNumbersOnTheSettingsMenuOffersAllThreeChoices()
    {
        var settings = Read(File("summary", numbersOn: true));
        var row = Row();

        Assert.Equal("\"numbers\"", row.Change(settings, 1)?.Json);
        Assert.Equal("\"numbers\"", row.Activate(settings)?.Json);
        var last = Read(File("both", numbersOn: true));
        Assert.Equal("both", row.Value(last));
        Assert.Equal("\"summary\"", row.Activate(last)?.Json);
    }
}
