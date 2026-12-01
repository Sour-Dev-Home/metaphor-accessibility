using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The results screen's money and MAG (#166): the purse at the battle's start wipe against the purse after
/// "Victory", said once it settles. A fake purse and the layout animations the 2026-11-22 and 2026-11-23 Debug logs
/// recorded in, announcements out; the amounts are made up.</summary>
[Trait("Category", "Unit")]
public sealed class BattleRewardsTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly FakePurse purse = new() { MoneyNow = 1000, MagNow = 50 };
    private readonly BattleRewards rewards;

    public BattleRewardsTests() => rewards = new BattleRewards(purse, announcer, time);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Start() => rewards.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

    private void Won() =>
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            rewards.Keys([]);
        }
    }

    [Fact]
    public void AWinSaysTheMoneyAndMagGainedOnceTheyHold()
    {
        Start();
        Won();
        Wait(500);
        purse.MoneyNow = 1240;
        Wait(100);
        purse.MagNow = 80;
        Wait(BattleRewards.SettleMilliseconds + 200);

        Assert.Equal(["Gained 240 money, 1240 in all, and 30 MAG"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    private (int Exp, int ArchetypeExp, int Money, int Magla)? table = (160, 60, 125, 350);

    private BattleRewards WithTable(bool expOn = true) => new(purse, announcer, time)
    {
        TableRewards = () => table,
        ExpOn = () => expOn,
    };

    private void Wait(BattleRewards each, long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            each.Keys([]);
        }
    }

    private static void Won(BattleRewards each)
    {
        each.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        each.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
    }

    [Fact]
    public void WithRewardExpOnTheResultsLineIsSaidAfterVictoryHasPlayedAndThePurseAfter()
    {
        var withExp = WithTable();
        Won(withExp);
        // #1092, by ear 2026-11-30: queued as "Victory" played, with the game's victory sounds, only its end was heard.
        Assert.Empty(Said());
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds - 100);
        Assert.Empty(Said());
        Wait(withExp, 100);

        Assert.Equal(["Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        table = null;
        purse.MoneyNow = 1240;
        purse.MagNow = 80;
        Wait(withExp, BattleRewards.SettleMilliseconds * 3);

        Assert.Equal(
            ["Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG", "Gained 240 money, 1240 in all, and 30 MAG"],
            Said());
    }

    [Fact]
    public void WhatQueuesBehindTheResultsLineWaitsForIt()
    {
        var withExp = WithTable();
        var behind = withExp.Behind(announcer);
        Won(withExp);
        // The quest line came 280 ms after "Victory" on 2026-11-30.
        Wait(withExp, 300);
        behind.Announce(new Announcement("You have reportable quests", Interrupt: false));
        Assert.Empty(Said());
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        behind.Announce(new Announcement("Later", Interrupt: false));

        Assert.Equal(["Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG", "You have reportable quests", "Later"],
            Said());
    }

    [Fact]
    public void WithNoResultsLineWhatQueuesBehindIsSaidAtOnce()
    {
        var off = WithTable(expOn: false);
        Won(off);
        off.Behind(announcer).Announce(new Announcement("You have reportable quests", Interrupt: false));

        Assert.Equal(["You have reportable quests"], Said());
    }

    // The reads that release the results line come only while the rewards are on; off, it would hold the quest line.
    [Fact]
    public void WithTheRewardsOffNoResultsLineWaitsAndNothingIsHeldBehind()
    {
        var off = new BattleRewards(purse, announcer, time)
        {
            TableRewards = () => table,
            ExpOn = () => true,
            On = () => false,
        };
        Won(off);
        off.Behind(announcer).Announce(new Announcement("You have reportable quests", Interrupt: false));

        Assert.Equal(["You have reportable quests"], Said());
    }

    [Fact]
    public void ANewBattleDropsAResultsLineNotYetSaid()
    {
        var withExp = WithTable();
        var behind = withExp.Behind(announcer);
        Won(withExp);
        behind.Announce(new Announcement("You have reportable quests", Interrupt: false));
        withExp.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds * 2);

        Assert.Empty(Said());
    }

    [Fact]
    public void TheResultsLineIsOnScreenFromWhenItIsSaidUntilThePurseRises()
    {
        var withExp = WithTable();
        Won(withExp);
        Assert.Null(withExp.OnScreen);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        Assert.Equal("Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG", withExp.OnScreen);
        // 2026-11-30: the purse rose 79 s after "Victory", as the results closed.
        Wait(withExp, 79_000);
        Assert.NotNull(withExp.OnScreen);
        purse.MoneyNow = 1240;
        Wait(withExp, 100);
        Assert.Null(withExp.OnScreen);
        Wait(withExp, BattleRewards.SettleMilliseconds * 2);

        Assert.Equal(
            ["Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG", "Gained 240 money, 1240 in all"], Said());
    }

    [Fact]
    public void TheResultsLineLeavesTheScreenWithTheWatchOrANewBattle()
    {
        var withExp = WithTable();
        Won(withExp);
        Wait(withExp, BattleRewards.WaitMilliseconds + 100);
        Assert.Null(withExp.OnScreen);

        Won(withExp);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        Assert.NotNull(withExp.OnScreen);
        withExp.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        Assert.Null(withExp.OnScreen);
    }

    // The purse's rise is what takes the line off the screen; with none to come, X would stay the mod's.
    [Fact]
    public void WithNoPurseRiseToCloseItTheResultsLineIsNeverOnScreen()
    {
        table = (160, 60, 0, 0);
        var noMoney = WithTable();
        Won(noMoney);
        Wait(noMoney, BattleRewards.ResultsDelayMilliseconds);
        Assert.Equal(["Gained 160 EXP and 60 archetype EXP"], Said());
        Assert.Null(noMoney.OnScreen);

        table = (160, 60, 125, 350);
        purse.MoneyNow = null;
        var unread = WithTable();
        Won(unread);
        Wait(unread, BattleRewards.ResultsDelayMilliseconds);
        Assert.Equal(2, Said().Count);
        Assert.Null(unread.OnScreen);
    }

    // A line queued behind while the results line is being said still comes after it.
    [Fact]
    public void ALineQueuedWhileTheResultsLineIsBeingSaidComesAfterIt()
    {
        BattleRewards? withExp = null;
        IAnnouncer? behind = null;
        var said = new RecordingAnnouncer();
        var during = new DuringAnnounce(said, () => behind!.Announce(new Announcement("Quest", Interrupt: false)));
        withExp = new BattleRewards(purse, during, time) { TableRewards = () => table, ExpOn = () => true };
        behind = withExp.Behind(said);
        Won(withExp);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal(["Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG", "Quest"],
            said.Said.Select(line => line.Text));
    }

    [Theory]
    [InlineData(160, 60, 125, 350, "Gained 160 EXP, 60 archetype EXP, 125 money and 350 MAG")]
    [InlineData(160, 60, 0, 0, "Gained 160 EXP and 60 archetype EXP")]
    [InlineData(160, 0, 125, 350, "Gained 160 EXP, 125 money and 350 MAG")]
    [InlineData(0, 0, 125, 0, "Gained 125 money")]
    [InlineData(0, 0, 0, 0, null)]
    public void TheResultsLineSaysWhatTheTableGives(int exp, int archetypeExp, int money, int mag, string? says) =>
        Assert.Equal(says, BattleRewards.ResultsSays(exp, archetypeExp, money, mag));

    [Fact]
    public void RewardExpOffOrUnknownSaysNoExpLine()
    {
        var off = new BattleRewards(purse, announcer, time)
        {
            TableRewards = () => (160, 60, 125, 350),
            ExpOn = () => false,
        };
        var unknown = new BattleRewards(purse, announcer, time)
        {
            TableRewards = () => null,
            ExpOn = () => true,
        };
        foreach (var each in new[] { off, unknown })
        {
            each.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
            each.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
        }

        Assert.Empty(Said());
    }

    [Fact]
    public void OnlyWhatRoseIsSaidAndOnlyOnce()
    {
        Start();
        Won();
        purse.MagNow = 62;
        Wait(BattleRewards.SettleMilliseconds * 3);
        purse.MagNow = 70;
        Wait(BattleRewards.SettleMilliseconds * 3);

        Assert.Equal(["Gained 12 MAG"], Said());
    }

    [Theory]
    [InlineData(240, 0, 1240, "Gained 240 money, 1240 in all")]
    [InlineData(0, 30, 1000, "Gained 30 MAG")]
    [InlineData(240, 30, 1240, "Gained 240 money, 1240 in all, and 30 MAG")]
    [InlineData(0, 0, 1000, null)]
    public void TheMoneyGainedIsSaidWithTheMoneyHeld(int money, int mag, int held, string? says) =>
        Assert.Equal(says, BattleRewards.Says(money, mag, held));

    [Fact]
    public void AnEscapeOrALossSaysNothing()
    {
        Start();
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.EscapedAnimation));
        purse.MoneyNow = 900;
        Wait(BattleRewards.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void AWinWithNoChangeForTheWholeWaitSaysNothingAfter()
    {
        Start();
        Won();
        Wait(BattleRewards.WaitMilliseconds + 100);
        purse.MoneyNow = 2000;
        Wait(BattleRewards.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void AWinWithNoStartSeenOrAnUnreadPurseSaysNothing()
    {
        Won();
        purse.MoneyNow = 2000;
        Wait(BattleRewards.SettleMilliseconds * 3);
        purse.MoneyNow = null;
        Start();
        purse.MoneyNow = 1000;
        Won();
        purse.MoneyNow = 3000;
        Wait(BattleRewards.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }

    /// <summary>Runs <paramref name="during"/> once before passing the first line on, as another thread might while it
    /// is being announced.</summary>
    private sealed class DuringAnnounce(IAnnouncer next, Action during) : IAnnouncer
    {
        private bool ran;

        public void Announce(Announcement announcement)
        {
            if (!ran)
            {
                ran = true;
                during();
            }
            next.Announce(announcement);
        }
    }

    private sealed class FakePurse : IBattlePurse
    {
        public int? MoneyNow { get; set; }

        public int? MagNow { get; set; }

        public int? Money() => MoneyNow;

        public int? Mag() => MagNow;
    }
}
