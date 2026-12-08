using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>#1092: the results line from the results screen's own numbers, said while the screen is up, instead of from
/// the purse's rise after the player presses A. The numbers are the 2026-12-01d screen's (EXP 1067, archetype EXP 467,
/// money 444, MAG 1559); a fake purse rises by the same money and MAG as the screen closes.</summary>
[Trait("Category", "Unit")]
public sealed class BattleResultsScreenTests
{
    private const string Line = "Gained 1067 experience, 467 archetype experience, 1559 MAG, and 444 money";

    private static readonly BattleResultNumbers Shown = new(1067, 467, 444, 1559);

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly FakePurse purse = new() { MoneyNow = 1000, MagNow = 50 };
    private bool screenOn = true;
    private bool expOn = true;
    private bool on = true;
    private readonly BattleRewards rewards;

    public BattleResultsScreenTests() => rewards = new BattleRewards(purse, announcer, time)
    {
        ScreenOn = () => screenOn,
        ExpOn = () => expOn,
        On = () => on,
    };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Start() => rewards.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

    private void Won() => rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            rewards.Keys([]);
        }
    }

    // The purse rises by the screen's money and MAG as the player presses A to close it.
    private void Close()
    {
        purse.MoneyNow += 444;
        purse.MagNow += 1559;
        Wait(BattleRewards.SettleMilliseconds * 3);
    }

    [Fact]
    public void TheScreensNumbersAreSaidWhileItIsUpAndThePurseSaysNothingMore()
    {
        Start();
        Won();
        Wait(1_000);
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal([Line], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.Equal(Line, rewards.OnScreen);
        Close();

        Assert.Equal([Line], Said());
        Assert.Null(rewards.OnScreen);
    }

    // #1450, the maintainer's Debug log of 2026-12-03 (mark 13, a mimic chest fight, "Purification Result"): the fight
    // played no start wipe, and the purse already stood 63 money and 92 MAG over the last wipe's reading, 350 s back.
    // Measured from there, that was said first, and the watch it spent never saw the real rise take the line off the
    // screen, so the repeat key said it twice minutes later.
    [Fact]
    public void GainsBeforeVictoryAreNeitherSaidNorKeepTheLineOnScreen()
    {
        Start();
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.EscapedAnimation));
        purse.MoneyNow += 63;
        purse.MagNow += 92;
        Won();
        Wait(1_000);
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal([Line], Said());
        Close();

        Assert.Equal([Line], Said());
        Assert.Null(rewards.OnScreen);
    }

    [Fact]
    public void AScreenOpenedBeforeVictoryPlaysIsSaidAfterIt()
    {
        Start();
        rewards.Opened(Shown);
        Wait(200);
        Assert.Empty(Said());
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds - 100);
        Assert.Empty(Said());
        Wait(100);

        Assert.Equal([Line], Said());
    }

    // The 2026-12-04c by-ear session (Debug, main 500e91b0, game build 548ddc95…): chapter 1's story fights filled the
    // screen with afterVictory=False and played no "Victory", so the line waited for one and was never said.
    [Fact]
    public void AScreenWithNoVictoryIsSaidAfterItsWait()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds - 100);
        Assert.Empty(Said());
        Wait(150);

        Assert.Equal([Line], Said());
        Close();
        Assert.Equal([Line], Said());
    }

    [Fact]
    public void AVictoryAfterTheScreenWasSaidAloneSaysItNoMore()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Close();

        Assert.Equal([Line], Said());
    }

    [Fact]
    public void AScreenFilledAgainAfterItWasSaidAloneIsNotSaidAgainButTheNextBattlesIs()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Assert.Equal([Line], Said());
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);

        Assert.Equal([Line, Line], Said());
    }

    [Fact]
    public void AScreenHeardBeforeVictoryAndFilledAgainIsSaidOnce()
    {
        Start();
        rewards.Opened(Shown);
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal([Line], Said());
    }

    // 2026-12-04c: "Mage Fire: Enemy, 69, defeated" was said about 100 s after the fight, when the battle scene ended
    // after the level-up screens. The screen's fill ends the action first, so its line comes before the results.
    [Fact]
    public void TheScreenEndsTheLastActionSoItsLineComesFirst()
    {
        var hits = new HitLines(announcer, time, _ => null) { ActionsOn = () => true };
        var told = new BattleRewards(purse, announcer, time)
        {
            ScreenOn = () => true,
            ExpOn = () => true,
            ScreenOpened = hits.Actions.Ended,
        };
        told.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        hits.ActionStarted();
        hits.Actions.Named("Mage Fire");
        hits.Observe(new BattleHit(0x13a144b38, -78, 0, 1, BattleSide.Enemy, HpMax: 200));
        Assert.Equal(["Mage Fire"], Said());
        told.Opened(Shown);
        Assert.Equal(["Mage Fire", "Enemy, 78, defeated"], Said());
        for (var waited = 0L; waited <= BattleRewards.ScreenAloneMilliseconds; waited += 50)
        {
            time.Advance(50);
            told.Keys([]);
        }

        Assert.Equal(["Mage Fire", "Enemy, 78, defeated", Line], Said());
    }

    [Fact]
    public void AScreenFilledTwiceIsSaidOnce()
    {
        Start();
        Won();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);
        Close();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal([Line], Said());
    }

    [Fact]
    public void AScreenOpenedLongAfterVictoryIsSaidAtOnce()
    {
        Start();
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);
        rewards.Opened(Shown);
        Wait(50);

        Assert.Equal([Line], Said());
    }

    [Fact]
    public void WithTheScreenSettingOffThePurseSaysTheLineAsBefore()
    {
        screenOn = false;
        Start();
        Won();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);
        Assert.Empty(Said());
        Close();

        Assert.Equal(["Gained 1559 MAG and 444 money"], Said());
    }

    [Fact]
    public void WithTheRewardsOffNothingIsSaid()
    {
        on = false;
        Start();
        Won();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);

        Assert.Empty(Said());
    }

    [Fact]
    public void WithRewardExpOffTheScreenLineSaysMoneyAndMagOnly()
    {
        expOn = false;
        Start();
        Won();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds);
        Close();

        Assert.Equal(["Gained 1559 MAG and 444 money"], Said());
    }

    [Fact]
    public void WhenTheScreenIsNotHeardThePurseLineIsTheFallback()
    {
        Start();
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);
        Close();

        Assert.Equal(["Gained 1559 MAG and 444 money"], Said());
    }

    [Fact]
    public void AScreenFromAnEarlierBattleIsNotSaidInTheNext()
    {
        Start();
        rewards.Opened(Shown);
        Start();
        Won();
        Wait(BattleRewards.ResultsDelayMilliseconds * 2);
        Close();

        Assert.Equal(["Gained 1559 MAG and 444 money"], Said());
    }

    // #1764, the 2026-12-08 by-ear log (Debug, main b8daf254, game build 548ddc95…): a fight with no start wipe filled
    // its screen 675 s after the last fight's was said alone, and the once-a-battle guard, never reset, kept it unsaid.
    [Fact]
    public void ANextFightWithNoStartWipeIsSaidAlone()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Close();
        Wait(BattleRewards.SameScreenMilliseconds);
        rewards.Opened(new BattleResultNumbers(100, 200, 800, 600));
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);

        Assert.Equal(
            [Line, "Gained 100 experience, 200 archetype experience, 600 MAG, and 800 money"], Said());
    }

    // The same, with the same numbers as the last fight's, and with a "Victory" (#1450's mimic chest fight played one).
    [Fact]
    public void ANextFightWithNoStartWipeIsSaidEvenWithTheSameNumbers()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Close();
        Wait(BattleRewards.SameScreenMilliseconds);
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        Wait(BattleRewards.SameScreenMilliseconds);
        Won();
        rewards.Opened(Shown);
        Wait(BattleRewards.ResultsDelayMilliseconds + 100);

        Assert.Equal([Line, Line, Line], Said());
    }

    // A fill with other numbers is another screen, however soon it comes.
    [Fact]
    public void AFillWithOtherNumbersIsSaidEvenSoonAfter()
    {
        Start();
        rewards.Opened(Shown);
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);
        rewards.Opened(new BattleResultNumbers(100, 200, 800, 600));
        Wait(BattleRewards.ScreenAloneMilliseconds + 100);

        Assert.Equal(
            [Line, "Gained 100 experience, 200 archetype experience, 600 MAG, and 800 money"], Said());
    }

    [Fact]
    public void ARankUpSentBehindIsSaidAfterTheScreenLine()
    {
        var behind = rewards.Behind(announcer);
        Start();
        Won();
        rewards.Opened(Shown);
        Wait(300);
        behind.Announce(new Announcement("Hulkenberg's archetype ranked up, 9 to 10", Interrupt: false));
        Wait(BattleRewards.ResultsDelayMilliseconds);

        Assert.Equal([Line, "Hulkenberg's archetype ranked up, 9 to 10"], Said());
    }

    private sealed class FakePurse : IBattlePurse
    {
        public int? MoneyNow { get; set; }

        public int? MagNow { get; set; }

        public int? Money() => MoneyNow;

        public int? Mag() => MagNow;
    }
}
