using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Who a boost or drop landed on (#1971): the game's nameless banner says that a stat changed, a change in the
/// unit records says who and what, and an action's changes are one line. Made-up records, units and words, with the
/// banners' labels.</summary>
[Trait("Category", "Unit")]
public sealed class StatChangeLinesTests
{
    private const string DefenceUp = "jyokyo_helpText_DEFUP";
    private const string AttackDown = "jyokyo_helpText_ATKDOWN";
    private const long Slime = 0xa0;
    private const long Bat = 0xb0;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Units units = new();
    private readonly ManualTime time = new();
    private readonly Fighting scene = new();
    private readonly HitLines hits;
    private readonly StatChangeLines lines;

    public StatChangeLinesTests()
    {
        hits = new HitLines(new SilentAnnouncer(), time, unit => unit == 2 ? "Strohl" : null);
        lines = new StatChangeLines(units, units, hits, scene, announcer, time) { On = () => true };
        units.Strohl = new PartyMember(1, 2, 300, 400, Buffs: Stages());
        foreach (var enemy in new[] { Slime, Bat })
        {
            hits.Observe(new BattleHit(enemy, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
            units.Enemies[enemy] = Stages();
        }
        Read();
    }

    private static UnitBuffs Stages(int attack = 0, int defence = 0, int evasion = 0, int hit = 0, int turns = 3) =>
        UnitBuffs.From([
            unchecked((byte)attack), unchecked((byte)defence), unchecked((byte)evasion), unchecked((byte)hit),
            Turns(attack, turns), Turns(defence, turns), Turns(evasion, turns), Turns(hit, turns)])!;

    private static byte Turns(int stage, int turns) => stage == 0 ? (byte)0 : (byte)turns;

    private void Member(UnitBuffs buffs) => units.Strohl = units.Strohl! with { Buffs = buffs };

    private void Read(long after = StatChangeLines.ReadEveryMilliseconds)
    {
        time.Advance(after);
        lines.Keys([]);
    }

    private void Settle()
    {
        for (var waited = 0L; waited <= StatChangeLines.SettleMilliseconds + StatChangeLines.ReadEveryMilliseconds; waited += 50)
        {
            Read(50);
        }
    }

    private IReadOnlyList<string> Said => [.. announcer.Said.Select(said => said.Text)];

    // The 2026-12-15 recording's order: the banner, then the first read that has the new stage 119 ms later.
    [Fact]
    public void AnEnemysBoostReadJustAfterItsBannerIsSaidWithWho()
    {
        Assert.True(lines.Banner(DefenceUp, "Defence rose!"));
        units.Enemies[Bat] = Stages(defence: 1);
        Read(119);
        Read();
        Assert.Empty(Said);

        Settle();

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Second enemy, defence up", said.Text);
        Assert.Equal(SpeechKind.BattleEvent, said.Kind);
        Assert.False(said.Interrupt);
    }

    [Fact]
    public void AMembersDropReadBeforeItsBannerIsSaidWithTheName()
    {
        Member(Stages(attack: -1));
        Read();
        Assert.True(lines.Banner(AttackDown, "Attack fell!"));
        Settle();

        Assert.Equal(["Strohl attack down"], Said);
    }

    [Fact]
    public void AChangeOnSeveralUnitsIsOneLineHoweverManyBannersShow()
    {
        lines.Banner("jyokyo_helpText_DEFUP_ALL", "Everyone's defence rose!");
        units.Enemies[Slime] = Stages(defence: 1);
        Read();
        lines.Observe(new BattleHit(Bat, 0, 50, 1, BattleSide.Enemy, HpMax: 60));
        units.Enemies[Bat] = Stages(defence: 1);
        Settle();
        Assert.Equal(["First enemy, defence up; Second enemy, defence up"], Said);

        // Its own banner, a second after: everyone in it was said.
        lines.Banner(DefenceUp, "Defence rose!");
        Settle();

        Assert.Single(Said);
    }

    [Fact]
    public void AUnitBoostedTwiceIsSaidOnceAsItEnded()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 1));
        Read();
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 2));
        Settle();

        Assert.Equal(["Strohl defence up 2 levels"], Said);
    }

    [Fact]
    public void ABoostWhoseTurnsAreRefreshedIsSaidExtended()
    {
        Member(Stages(defence: 1, turns: 1));
        Read();
        Read(4_000); // Its own banner is long past.
        Read();

        lines.Banner("jyokyo_helpText_ADD_STATUS_UP", "The boost lasts longer!");
        Member(Stages(defence: 1, turns: 3));
        Settle();

        Assert.Equal(["Strohl defence up extended"], Said);
    }

    [Fact]
    public void ABannerNoChangeExplainsIsSaidAsTheGameWordsIt()
    {
        units.Enemies[Bat] = null;
        lines.Banner(DefenceUp, "Defence rose!");
        // Another stat's loss isn't what the banner means.
        Member(Stages(attack: 1));
        Settle();

        Assert.Equal(["Defence rose!"], Said);
    }

    [Fact]
    public void ABannerWithNoBattleReadIsStillSaid()
    {
        scene.On = false;
        Read(StatChangeLines.AskSceneEveryMilliseconds);
        lines.Banner(DefenceUp, "Defence rose!");
        Settle();

        Assert.Equal(["Defence rose!"], Said);
    }

    [Fact]
    public void ABoostThatEndsADropSaysNormalAndOneThatSoftensItSaysStill()
    {
        Member(Stages(attack: -1));
        units.Enemies[Slime] = Stages(attack: -2);
        Read();
        lines.ActionStarted();

        lines.Banner("jyokyo_helpText_ATKUP_ALL", "Everyone's attack rose!");
        Member(Stages());
        units.Enemies[Slime] = Stages(attack: -1);
        Settle();

        Assert.Equal(["Strohl attack back to normal; First enemy, attack still down"], Said);
    }

    [Theory]
    [InlineData("jyokyo_helpText_HIT_AVOUP", 0, 0, 1, "Strohl hit and evasion up")]
    [InlineData("jyokyo_helpText_BIG_ATK_DEFDOWN_ALL", -2, -2, 0, "Strohl attack down 2 levels, defence down 2 levels")]
    [InlineData("jyokyo_helpText_STATUS_UP", 1, 1, 1, "Strohl attack up, defence up, hit and evasion up")]
    public void ABannerOfSeveralStatsSaysEach(string label, int attack, int defence, int accuracy, string expected)
    {
        lines.Banner(label, "Stats changed!");
        Member(Stages(attack, defence, accuracy, accuracy));
        Settle();

        Assert.Equal([expected], Said);
    }

    [Fact]
    public void TheNextActionSaysTheLastOnesChangesAtOnceAndTakesNoneOfThem()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 1));
        time.Advance(50);
        lines.ActionStarted();
        Assert.Equal(["Strohl defence up"], Said);

        lines.Banner(DefenceUp, "Defence rose!");
        Settle();

        Assert.Equal(["Strohl defence up", "Defence rose!"], Said);
    }

    [Fact]
    public void HitsStillLandingHoldTheLineOnlySoLong()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 1));
        for (var waited = 0L; waited < StatChangeLines.LongestMilliseconds; waited += 200)
        {
            Assert.Empty(Said);
            lines.Observe(new BattleHit(Slime, -1, 50, 1, BattleSide.Enemy, HpMax: 60));
            Read();
        }

        Assert.Equal(["Strohl defence up"], Said);
    }

    [Theory]
    [InlineData("jyokyo_helpText_RESET_DEF")]
    [InlineData("jyokyo_helpText_RESET_STATUS_DOWN")]
    [InlineData("jyokyo_helpText_CRIUP")]
    [InlineData("jyokyo_helpText_TAIRETSU_FRONT")]
    public void OtherBannersAreLeftToTheBanners(string label) => Assert.False(lines.Banner(label, "Something!"));

    [Fact]
    public void TurnedOffItTakesNoBanner()
    {
        var off = new StatChangeLines(units, units, hits, scene, announcer, time);

        Assert.False(off.Banner(DefenceUp, "Defence rose!"));
    }

    // One banner for two targets, one of them unread: who can't be read is still heard of, as the game words it.
    [Fact]
    public void ABannerBesideAHitUnitThatCantBeReadIsSaidToo()
    {
        units.Enemies[Bat] = null;
        lines.ActionStarted();
        lines.Observe(new BattleHit(Bat, 0, 50, 1, BattleSide.Enemy, HpMax: 60));
        lines.Banner("jyokyo_helpText_DEFUP_ALL", "Everyone's defence rose!");
        units.Enemies[Slime] = Stages(defence: 1);
        Settle();

        Assert.Equal(["First enemy, defence up. Everyone's defence rose!"], Said);
    }

    [Fact]
    public void ABannerPastTheChangesSaidIsSaidAsTheGameWordsIt()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        units.Enemies[Slime] = Stages(defence: 1);
        Settle();
        lines.Banner(DefenceUp, "Defence rose!");
        Settle();

        Assert.Equal(["First enemy, defence up", "Defence rose!"], Said);
    }

    [Fact]
    public void TwoStatsWithABannerEachAreOneLine()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        lines.Banner(AttackDown, "Attack fell!");
        Member(Stages(attack: -1, defence: 1));
        Settle();

        Assert.Equal(["Strohl attack down, defence up"], Said);
    }

    [Fact]
    public void BannersASecondApartAfterOneCastAreAllAnsweredFor()
    {
        Member(Stages(defence: 1));
        units.Enemies[Slime] = Stages(defence: 1);
        units.Enemies[Bat] = Stages(defence: 1);
        for (var banner = 0; banner < 3; banner++)
        {
            lines.Banner(DefenceUp, "Defence rose!");
            for (var waited = 0; waited < 1600; waited += 200)
            {
                Read();
            }
        }

        Assert.Equal(["Strohl defence up; First enemy, defence up; Second enemy, defence up"], Said);
    }

    [Fact]
    public void AWearOffIsntTakenForADrop()
    {
        Member(Stages(attack: 1, turns: 0));
        Read();
        lines.Banner(AttackDown, "Attack fell!");
        Member(Stages());
        Settle();

        Assert.Equal(["Attack fell!"], Said);
    }

    [Fact]
    public void AChangeBeforeTheActionIsntItsOwn()
    {
        Member(Stages(defence: 1));
        lines.ActionStarted();
        lines.Banner(DefenceUp, "Defence rose!");
        Settle();

        Assert.Equal(["Defence rose!"], Said);
    }

    [Fact]
    public void TheBattlesEndSaysWhatWaits()
    {
        Read(StatChangeLines.AskSceneEveryMilliseconds);
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 1));
        Read();
        scene.On = false;
        // Hits still landing would hold the line past the end.
        for (var waited = 200; waited < StatChangeLines.AskSceneEveryMilliseconds; waited += 200)
        {
            Assert.Empty(Said);
            lines.Observe(new BattleHit(Slime, -1, 50, 1, BattleSide.Enemy, HpMax: 60));
            Read();
        }

        Assert.Equal(["Strohl defence up"], Said);
    }

    [Fact]
    public void AKnockOutsLostStagesAreNotADrop()
    {
        Member(Stages(attack: 1));
        Read();
        lines.ActionStarted();
        lines.Banner(AttackDown, "Attack fell!");
        units.Strohl = units.Strohl! with { Buffs = Stages(), Conditions = UnitStatusWords.KnockedOutBit };
        Settle();

        Assert.Equal(["Attack fell!"], Said);
    }

    [Fact]
    public void AfterAGapAnOldReadIsNoBaselineAndABannerIsStillSaid()
    {
        lines.Banner(DefenceUp, "Defence rose!");
        Member(Stages(defence: 1));
        Read(StatChangeLines.StaleMilliseconds + 1);

        Assert.Equal(["Defence rose!"], Said);
    }

    private sealed class Fighting : IBattleScene
    {
        public bool On { get; set; } = true;

        public bool InBattle() => On;
    }

    private sealed class Units : IBattleParty, IBattleUnits
    {
        public PartyMember? Strohl { get; set; }

        public Dictionary<long, UnitBuffs?> Enemies { get; } = [];

        public IReadOnlyList<PartyMember> Members() => Strohl is { } member ? [member] : [];

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => 0;

        public UnitBuffs? Buffs(long record) => Enemies.GetValueOrDefault(record);
    }
}
