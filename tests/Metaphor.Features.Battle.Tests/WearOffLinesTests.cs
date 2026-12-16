using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A buff or ailment wearing off by itself (#164): the game's nameless banner says that something wore off, a
/// change in the unit records says who and what, and a burst is one line. Made-up records, units and words only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class WearOffLinesTests
{
    private const string ResetAttack = "jyokyo_helpText_RESET_ATK";
    private const string Recovered = "jyokyo_helpText_BAD_RECOVER";
    private const long Slime = 0xa0;
    private const int Poison = 0x1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Party party = new();
    private readonly ManualTime time = new();
    private readonly HitLines hits;
    private readonly WearOffLines lines;

    public WearOffLinesTests()
    {
        hits = new HitLines(new SilentAnnouncer(), time, unit => unit == 2 ? "Strohl" : null);
        lines = Lines(on: true);
        party.Members.Add(new PartyMember(1, 2, 300, 400, Buffs: Stages(attack: 1)));
    }

    private readonly Fighting scene = new();

    private WearOffLines Lines(bool on) => new(party, party, hits, scene, announcer, time)
    {
        On = () => on,
        Name = bit => bit == Poison ? "Poison" : null,
    };

    private static UnitBuffs Stages(int attack = 0, int defence = 0, int evasion = 0, int hit = 0) =>
        UnitBuffs.From([(byte)attack, unchecked((byte)defence), (byte)evasion, (byte)hit, 0, 0, 0, 0])!;

    private void Member(UnitBuffs buffs, int conditions = 0) =>
        party.Members[0] = party.Members[0] with { Buffs = buffs, Conditions = conditions };

    private void Read(long after = WearOffLines.ReadEveryMilliseconds)
    {
        time.Advance(after);
        lines.Keys([]);
    }

    private IReadOnlyList<string> Said => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void ABuffEndingWithItsBannerIsSaidWithWhoOnceTheBurstSettles()
    {
        Read();
        Member(Stages());
        Read();

        Assert.True(lines.Banner(ResetAttack, "Attack returned to normal!"));
        Read();
        Assert.Empty(Said);

        Read(WearOffLines.SettleMilliseconds);
        var said = Assert.Single(announcer.Said);
        Assert.Equal("Wore off: Strohl attack up", said.Text);
        Assert.Equal(SpeechKind.BattleEvent, said.Kind);
        Assert.False(said.Interrupt);
    }

    [Fact]
    public void ABurstAcrossPartyAndEnemiesIsOneLine()
    {
        hits.Observe(new BattleHit(Slime, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        party.Bits[Slime] = Poison;
        Member(Stages(attack: 1, defence: -1, evasion: 1, hit: 1));
        Read();
        Member(Stages());
        party.Bits[Slime] = 0;
        Read();

        lines.Banner(ResetAttack, "Attack returned to normal!");
        lines.Banner("jyokyo_helpText_RESET_DEF", "Defence returned to normal!");
        lines.Banner("jyokyo_helpText_RESET_HIT_AVO", "Hit rate and evasion returned to normal!");
        lines.Banner(Recovered, "Recovered from condition!");
        Read(WearOffLines.SettleMilliseconds);

        var enemy = hits.AllEnemies()[0].Label;
        Assert.Equal([$"Wore off: Strohl attack up, defence down, hit and evasion up; {enemy}, Poison"], Said);
    }

    [Fact]
    public void ALossWithNoBannerOfItsKindIsNotAWearOff()
    {
        Read();
        Member(Stages(), conditions: 0);
        Read();
        Member(Stages(attack: 1), conditions: Poison);
        Read();
        Member(Stages(attack: 1), conditions: 0);
        Read();

        // An ailment's banner doesn't explain the buff lost before it, which no buff banner came for.
        lines.Banner(Recovered, "Recovered from condition!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Wore off: Strohl Poison"], Said);
    }

    [Fact]
    public void ALossLongBeforeTheBannerIsNotItsWearOff()
    {
        Read();
        Member(Stages());
        Read();
        Read(WearOffLines.BannerAfterMilliseconds + 1);

        lines.Banner(ResetAttack, "Attack returned to normal!");
        Read(WearOffLines.SettleMilliseconds);

        // Nothing explains the banner, so the game's own line is said.
        Assert.Equal(["Attack returned to normal!"], Said);
    }

    [Fact]
    public void ABannerTheModCannotExplainIsSaidAsTheGameWordsIt()
    {
        Read();
        Member(Stages());
        Read();
        lines.Banner(ResetAttack, "Attack returned to normal!");
        lines.Banner("jyokyo_helpText_CURE_AUTO_OVER", "The HP recovery effect disappeared!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Wore off: Strohl attack up. The HP recovery effect disappeared!"], Said);
    }

    [Fact]
    public void AKnockOutIsNotAWearOff()
    {
        Read();
        Member(Stages(), conditions: UnitStatusWords.KnockedOutBit);
        Read();
        lines.Banner(ResetAttack, "Attack returned to normal!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Attack returned to normal!"], Said);
    }

    [Fact]
    public void OffOrAnotherBannerIsLeftToTheBanners()
    {
        Assert.False(Lines(on: false).Banner(ResetAttack, "Attack returned to normal!"));
        Assert.False(lines.Banner("jyokyo_helpText_BAD", "Afflicted with condition..."));
    }

    [Fact]
    public void TheBannersSayNothingForABannerItTakes()
    {
        var messages = new MessageFilePositions([new(BattleBanners.SituationFile, 2)]);
        messages.Observe(new MessageFileCompiled($"EN/{BattleBanners.SituationFile}", 10, $$"""
            @{{ResetAttack}}
            {
            Test returned to normal!
            <WAIT>
            }

            @jyokyo_helpText_A
            {
            Test rose!
            <WAIT>
            }
            """));
        var spoken = new RecordingAnnouncer();
        var banners = new BattleBanners(messages, spoken, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            WearOff = lines.Banner,
        };

        Assert.Null(banners.Shown(BattleBanners.SituationKind, 0));
        Assert.Equal("Test rose!", banners.Shown(BattleBanners.SituationKind, 1));
        Assert.Equal(["Test rose!"], spoken.Said.Select(said => said.Text));
    }

    // Reviewer of #164: a cure or a debuff cancelling a buff, a hit's own loss, is not taken by the next banner.
    [Fact]
    public void ALossJustAfterAHitOnTheUnitIsNotAWearOff()
    {
        Read();
        lines.Observe(new BattleHit(0x1000, 0, 300, 1, BattleSide.Ally, 1, 400, 2));
        Member(Stages());
        Read();
        lines.Banner(ResetAttack, "Attack returned to normal!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Attack returned to normal!"], Said);
    }

    // #2000, the 2026-12-15 session: a defence boost on an enemy ended 2090 ms after a plain damage hit on it and its
    // banner came 50 ms before the read; the 3000 ms hit quiet dropped the loss and the banner was said nameless.
    [Fact]
    public void ALossSecondsAfterAPlainDamageHitIsAWearOff()
    {
        Read();
        lines.Observe(new BattleHit(0x1000, -17, 124, 4096, BattleSide.Ally, 1, 141, 2));
        Read(2090);
        lines.Banner(ResetAttack, "Attack returned to normal!");
        Member(Stages());
        Read(WearOffLines.ReadEveryMilliseconds);
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Wore off: Strohl attack up"], Said);
    }

    [Fact]
    public void AnEnemysBoostEndingSecondsAfterAPlainHitIsSaidWithWho()
    {
        hits.Observe(new BattleHit(Slime, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        party.Boosts[Slime] = Stages(defence: 1);
        Read();
        lines.Observe(new BattleHit(Slime, -32, 40, 1, BattleSide.Enemy, HpMax: 60));
        Read(2090);
        lines.Banner("jyokyo_helpText_RESET_DEF", "Defence returned to normal!");
        party.Boosts[Slime] = Stages();
        Read();
        Read(WearOffLines.SettleMilliseconds);

        var enemy = hits.AllEnemies()[0].Label;
        Assert.Equal([$"Wore off: {enemy}, defence up"], Said);
    }

    // The row of a hit that takes conditions off, or gives them, is applied after its popup, so its losses are its own
    // even when it also does damage.
    [Theory]
    [InlineData(0x8000, 0)]
    [InlineData(0, 0x1)]
    public void ALossJustAfterADamagingHitThatRemovesOrGivesConditionsIsNotAWearOff(int removed, int inflicted)
    {
        Read();
        lines.Observe(new BattleHit(0x1000, -5, 295, 1, BattleSide.Ally, 1, 400, 2)
        {
            Removed = removed,
            Inflicted = inflicted,
        });
        Member(Stages());
        Read();
        lines.Banner(ResetAttack, "Attack returned to normal!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Attack returned to normal!"], Said);
    }

    [Fact]
    public void TheBattleEndingSaysABurstStillSettling()
    {
        Read();
        Member(Stages());
        Read();
        lines.Banner(ResetAttack, "Attack returned to normal!");
        scene.On = false;
        Read(WearOffLines.AskSceneEveryMilliseconds);

        Assert.Equal(["Wore off: Strohl attack up"], Said);
    }

    // Reviewer of #164: with the setting off no read runs, so what was kept before is stale when it comes back on.
    [Fact]
    public void AGapInTheReadsForgetsWhatWasKept()
    {
        Read();
        Member(Stages());
        Read(WearOffLines.StaleMilliseconds + 1);
        lines.Banner(ResetAttack, "Attack returned to normal!");
        Read(WearOffLines.SettleMilliseconds);

        Assert.Equal(["Attack returned to normal!"], Said);
    }

    private sealed class Fighting : IBattleScene
    {
        public bool On { get; set; } = true;

        public bool InBattle() => On;
    }

    private sealed class Party : IBattleParty, IBattleUnits
    {
        public List<PartyMember> Members { get; } = [];

        public Dictionary<long, int> Bits { get; } = [];

        public Dictionary<long, UnitBuffs> Boosts { get; } = [];

        public UnitBuffs? Buffs(long record) => Boosts.GetValueOrDefault(record);

        IReadOnlyList<PartyMember> IBattleParty.Members() => Members;

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => Bits.TryGetValue(record, out var bits) ? bits : null;
    }
}
