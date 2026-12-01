using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>#1092: with <c>battleRewardExp</c> on, the purse's line also says the awarded EXP and archetype EXP, the
/// party units' rise across the battle, which the 2026-12-01 capture saw land as the purse rose
/// (docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md). Units 1 and 2's numbers are that capture's; the screen
/// showed 1067 EXP, 467 archetype EXP, 444 money and 1559 MAG.</summary>
[Trait("Category", "Unit")]
public sealed class BattleRewardExpTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly FakePurse purse = new() { MoneyNow = 1000, MagNow = 50 };
    private readonly FakeParty party = new()
    {
        [1] = new UnitExp(348232, 9, 32990),
        [2] = new UnitExp(337971, 2, 9545),
    };

    private bool expOn = true;

    private BattleRewards Rewards() =>
        new(purse, announcer, time) { Party = party, ExpOn = () => expOn };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void WinAndClose(BattleRewards rewards)
    {
        rewards.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        rewards.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
        Wait(rewards, BattleRewards.ResultsDelayMilliseconds);
        // As the results close: the units' EXP and the purse rise before the purse's line is said.
        party[1] = new UnitExp(349299, 9, 33457);
        party[2] = new UnitExp(339038, 2, 10012);
        purse.MoneyNow = 1444;
        purse.MagNow = 1609;
        Wait(rewards, BattleRewards.SettleMilliseconds * 3);
    }

    private void Wait(BattleRewards rewards, long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            rewards.Keys([]);
        }
    }

    [Fact]
    public void TheMoneyLineSaysTheAwardedExpOnce()
    {
        WinAndClose(Rewards());

        Assert.Equal(["Gained 1067 experience, 467 archetype experience, 444 money, 1444 in all, and 1559 MAG"], Said());
    }

    [Fact]
    public void WithRewardExpOffTheMoneyLineSaysNoExp()
    {
        expOn = false;
        WinAndClose(Rewards());

        Assert.Equal(["Gained 444 money, 1444 in all, and 1559 MAG"], Said());
    }

    [Fact]
    public void WithRewardExpOffTheUnitsAreNotRead()
    {
        expOn = false;
        WinAndClose(Rewards());

        Assert.Equal(0, party.Reads);
    }

    [Fact]
    public void WithRewardsOffTheUnitsAreNotRead()
    {
        WinAndClose(new BattleRewards(purse, announcer, time) { Party = party, ExpOn = () => true, On = () => false });

        Assert.Equal(0, party.Reads);
    }

    [Theory]
    [InlineData(1067, 0, 0, 1559, "Gained 1067 experience and 1559 MAG")]
    [InlineData(1067, 467, 444, 0, "Gained 1067 experience, 467 archetype experience and 444 money, 1444 in all")]
    [InlineData(1067, 0, 444, 0, "Gained 1067 experience and 444 money, 1444 in all")]
    [InlineData(0, 0, 444, 1559, "Gained 444 money, 1444 in all, and 1559 MAG")]
    public void TheLineListsWhatRose(int exp, int archetypeExp, int money, int mag, string says) =>
        Assert.Equal(says, BattleRewards.Says(money, mag, 1444, exp, archetypeExp));

    private sealed class FakePurse : IBattlePurse
    {
        public int? MoneyNow { get; set; }

        public int? MagNow { get; set; }

        public int? Money() => MoneyNow;

        public int? Mag() => MagNow;
    }

    private sealed class FakeParty : Dictionary<int, UnitExp>, IPartyExp
    {
        public int Reads { get; private set; }

        public int LastUnit => 19;

        public UnitExp? Read(int unit)
        {
            Reads++;
            return TryGetValue(unit, out var exp) ? exp : null;
        }
    }
}
