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

        Assert.Equal(["Gained 30 MAG and 240 money"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.Equal(SpeechKind.BattleEvent, announcer.Said[0].Kind); // #1385
        Assert.True(announcer.Said[0].Lasting);
        Assert.NotNull(announcer.Said[0].Set);
        // #1450: kept, so the player's own move waits for the results line rather than cutting it.
        Assert.True(announcer.Said[0].Set!.Kept);
    }

    private (int Exp, int ArchetypeExp)? awarded = (160, 60);

    private BattleRewards WithExp(bool expOn = true) => new(purse, announcer, time)
    {
        AwardedExp = () => awarded,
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
        var withExp = WithExp();
        Won(withExp);
        // #1092, by ear 2026-11-30: queued as "Victory" played, with the game's victory sounds, only its end was heard.
        Assert.Empty(Said());
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds - 100);
        Assert.Empty(Said());
        Wait(withExp, 100);

        Assert.Equal(["Gained 160 experience and 60 archetype experience"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        awarded = null;
        purse.MoneyNow = 1240;
        purse.MagNow = 80;
        Wait(withExp, BattleRewards.SettleMilliseconds * 3);

        Assert.Equal(
            ["Gained 160 experience and 60 archetype experience", "Gained 30 MAG and 240 money"],
            Said());
        // #1385: one win's lines are one set, so neither replaces the other while they wait.
        Assert.All(announcer.Said, said => Assert.True(said.Kind == SpeechKind.BattleEvent && said.Lasting));
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
    }

    [Fact]
    public void WhatQueuesBehindTheResultsLineWaitsForIt()
    {
        var withExp = WithExp();
        var behind = withExp.Behind(announcer);
        Won(withExp);
        // The quest line came 280 ms after "Victory" on 2026-11-30.
        Wait(withExp, 300);
        behind.Announce(new Announcement("You have reportable quests", Interrupt: false));
        Assert.Empty(Said());
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        behind.Announce(new Announcement("Later", Interrupt: false));

        Assert.Equal(["Gained 160 experience and 60 archetype experience", "You have reportable quests", "Later"],
            Said());
    }

    [Fact]
    public void WithNoResultsLineWhatQueuesBehindIsSaidAtOnce()
    {
        var off = WithExp(expOn: false);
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
            AwardedExp = () => awarded,
            ExpOn = () => true,
            On = () => false,
        };
        Won(off);
        off.Behind(announcer).Announce(new Announcement("You have reportable quests", Interrupt: false));

        Assert.Equal(["You have reportable quests"], Said());
    }

    [Fact]
    public void ARankUpLineSentWhileThePurseIsRisingIsSaidAfterTheMoneyLine()
    {
        // 2026-12-01: the rank-up line was queued 34 ms before the results line.
        var behind = rewards.Behind(announcer);
        Start();
        Won();
        Wait(500);
        purse.MoneyNow = 1240;
        Wait(100);
        behind.Announce(new Announcement("Hulkenberg's archetype ranked up, 9 to 10", Interrupt: false));
        Assert.Empty(Said());
        Wait(BattleRewards.SettleMilliseconds + 200);

        Assert.Equal(["Gained 240 money", "Hulkenberg's archetype ranked up, 9 to 10"], Said());
    }

    [Fact]
    public void ARankUpLineSentAfterTheMoneyLineIsSaidAtOnce()
    {
        var behind = rewards.Behind(announcer);
        Start();
        Won();
        Wait(500);
        purse.MoneyNow = 1240;
        Wait(BattleRewards.SettleMilliseconds + 200);
        behind.Announce(new Announcement("Hulkenberg's archetype ranked up, 9 to 10", Interrupt: false));

        Assert.Equal(["Gained 240 money", "Hulkenberg's archetype ranked up, 9 to 10"], Said());
    }

    [Fact]
    public void ANewBattleDropsAResultsLineNotYetSaid()
    {
        var withExp = WithExp();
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
        var withExp = WithExp();
        Won(withExp);
        Assert.Null(withExp.OnScreen);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        Assert.Equal("Gained 160 experience and 60 archetype experience", withExp.OnScreen);
        // 2026-11-30: the purse rose 79 s after "Victory", as the results closed.
        Wait(withExp, 79_000);
        Assert.NotNull(withExp.OnScreen);
        purse.MoneyNow = 1240;
        Wait(withExp, 100);
        Assert.Null(withExp.OnScreen);
        Wait(withExp, BattleRewards.SettleMilliseconds * 2);

        Assert.Equal(
            ["Gained 160 experience and 60 archetype experience", "Gained 240 money"], Said());
    }

    [Fact]
    public void TheResultsLineLeavesTheScreenWithTheWatchOrANewBattle()
    {
        var withExp = WithExp();
        Won(withExp);
        Wait(withExp, BattleRewards.WaitMilliseconds + 100);
        Assert.Null(withExp.OnScreen);

        Won(withExp);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        Assert.NotNull(withExp.OnScreen);
        withExp.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        Assert.Null(withExp.OnScreen);
    }

    // #1970: the repeat key says nothing of the save left behind.
    [Fact]
    public void ALoadTakesTheResultsLineOffTheScreen()
    {
        var withExp = WithExp();
        Won(withExp);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);
        Assert.NotNull(withExp.OnScreen);

        withExp.Forget();

        Assert.Null(withExp.OnScreen);
    }

    // The purse's rise is what takes the line off the screen; with no purse read to watch, X would stay the mod's.
    [Fact]
    public void WithNoPurseToCloseItTheResultsLineIsNeverOnScreen()
    {
        purse.MoneyNow = null;
        var unread = WithExp();
        Won(unread);
        Wait(unread, BattleRewards.ResultsDelayMilliseconds);
        Assert.Equal(["Gained 160 experience and 60 archetype experience"], Said());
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
        withExp = new BattleRewards(purse, during, time) { AwardedExp = () => awarded, ExpOn = () => true };
        behind = withExp.Behind(said);
        Won(withExp);
        Wait(withExp, BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal(["Gained 160 experience and 60 archetype experience", "Quest"],
            said.Said.Select(line => line.Text));
    }

    // Money and MAG come only from the purse's line, so they are said once (2026-12-01 by ear, #1092).
    [Theory]
    [InlineData(160, 60, "Gained 160 experience and 60 archetype experience")]
    [InlineData(160, 0, "Gained 160 experience")]
    [InlineData(0, 60, "Gained 60 archetype experience")]
    [InlineData(0, 0, null)]
    public void TheResultsLineSaysTheAwardedExpOnly(int exp, int archetypeExp, string? says) =>
        Assert.Equal(says, ResultsLine.ExpSays(exp, archetypeExp));

    // The enemy tables' sums weren't what the screen awarded (2026-12-01 by ear, #1092): no source is read yet, so the
    // module leaves the EXP unset and a win says only the purse's line.
    [Fact]
    public void WithNoAwardedExpReadAWinSaysOnlyThePurse()
    {
        var unset = new BattleRewards(purse, announcer, time) { ExpOn = () => true };
        Won(unset);
        Wait(unset, BattleRewards.ResultsDelayMilliseconds);
        Assert.Empty(Said());
        purse.MoneyNow = 1444;
        purse.MagNow = 1609;
        Wait(unset, BattleRewards.SettleMilliseconds * 3);

        Assert.Equal(["Gained 1559 MAG and 444 money"], Said());
    }

    [Fact]
    public void RewardExpOffOrUnknownSaysNoExpLine()
    {
        var off = new BattleRewards(purse, announcer, time)
        {
            AwardedExp = () => (160, 60),
            ExpOn = () => false,
        };
        var unknown = new BattleRewards(purse, announcer, time)
        {
            AwardedExp = () => null,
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
    [InlineData(240, 0, "Gained 240 money")]
    [InlineData(0, 30, "Gained 30 MAG")]
    [InlineData(240, 30, "Gained 30 MAG and 240 money")]
    [InlineData(0, 0, null)]
    public void TheMoneyGainedIsSaid(int money, int mag, string? says) =>
        Assert.Equal(says, ResultsLine.Says(money, mag));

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

    // #1450: a battle may play no start wipe, so the purse is taken as "Victory" plays.
    [Fact]
    public void AWinWithNoStartSeenIsMeasuredFromVictory()
    {
        purse.MoneyNow = 1063;
        Won();
        purse.MoneyNow = 2063;
        Wait(BattleRewards.SettleMilliseconds * 3);

        Assert.Equal(["Gained 1000 money"], Said());
    }

    [Fact]
    public void AWinWithAnUnreadPurseSaysNothing()
    {
        Start();
        purse.MoneyNow = null;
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
