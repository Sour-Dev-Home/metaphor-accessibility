using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A condition newly set on a hit unit is said (#164): the unit's condition word as the hit lands, against the
/// one seen before; a named bit as "Enemy is poisoned", an unnamed one by its number while the mapping waits for a
/// by-ear run. Made-up records, bits and names.</summary>
[Trait("Category", "Unit")]
public sealed class NewConditionsTests
{
    private const long First = 0xA0;
    private const long Second = 0xB0;
    private const long Member = 0x1000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ConditionBits units = new();
    private readonly List<string> log = [];

    private NewConditions Make(IReadOnlyDictionary<int, string>? names = null) =>
        new(units, announcer, hit => hit.Side == BattleSide.Enemy ? $"Enemy {hit.Target:x}" : "Rowan")
        {
            Name = mask => names?.GetValueOrDefault(mask),
            Log = log.Add,
        };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private static BattleHit Hit(long target, BattleSide side = BattleSide.Enemy) => new(target, 0, 100, 4, side);

    [Fact]
    public void ABitSetSinceTheListIsSaidByItsName()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Enemies(0x5000, [First]);
        units[First] = 0x1;
        conditions.Observe(Hit(First));
        conditions.Observe(Hit(First));

        Assert.Equal(["Enemy a0, Test Poison"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        // #1459's reviewer: kinded, so the policy keeps it in turn behind the action lines, and never lets it go stale.
        Assert.Equal(SpeechKind.BattleEvent, announcer.Said[0].Kind);
        Assert.True(announcer.Said[0].Lasting);
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Contains("target=0xa0 side=Enemy was=0x0 now=0x1 new=0x1", log);
    }

    // #1449: with action lines on, the condition goes into its action's line ("Basilio Anxiety"), not a line of its own.
    [Fact]
    public void ANewConditionTakenIntoItsActionsLineSaysNothingItself()
    {
        var taken = new List<(long Target, string Part)>();
        var conditions = new NewConditions(units, announcer, _ => "Rowan")
        {
            Name = mask => mask == 0x1 ? "Test Anxiety" : null,
            InAction = (hit, part) =>
            {
                taken.Add((hit.Target, part));
                return true;
            },
        };
        units[Member] = 0;
        conditions.Observe(Hit(Member, BattleSide.Ally));
        units[Member] = 0x1 | 0x20000;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Empty(Said());
        Assert.Equal([(Member, "Test Anxiety"), (Member, "new condition 17")], taken);
    }

    [Fact]
    public void AnUnnamedBitIsSaidByNumber()
    {
        var conditions = Make();
        units[Member] = 0x4;
        conditions.Observe(Hit(Member, BattleSide.Ally));
        units[Member] = 0x4 | 0x20000;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Equal(["Rowan, new condition 17"], Said());
    }

    [Fact]
    public void TheFirstSightAStunAKnockOutAndAClearedBitSayNothing()
    {
        var conditions = Make();
        units[First] = 0x8;
        conditions.Observe(Hit(First));
        units[First] = 0x8 | NewConditions.SaidElsewhere;
        conditions.Observe(Hit(First));
        units[First] = 0;
        conditions.Observe(Hit(First));

        Assert.Empty(Said());
    }

    [Fact]
    public void APartyMemberIsRememberedIntoTheNextBattle()
    {
        var conditions = Make();
        units[Member] = 0;
        conditions.Observe(Hit(Member, BattleSide.Ally));
        conditions.Enemies(0x6000, [First]);
        units[Member] = 0x2;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Equal(["Rowan, new condition 1"], Said());
    }

    [Fact]
    public void ANewListForgetsTheLastBattlesRecords()
    {
        var conditions = Make();
        units[First] = 0;
        conditions.Enemies(0x5000, [First]);
        units[First] = 0x2;
        conditions.Enemies(0x6000, [Second]);
        conditions.Observe(Hit(First));

        Assert.Empty(Said());
    }

    [Fact]
    public void AnUnknownSideOrAnUnreadWordSaysNothing()
    {
        var conditions = Make();
        units[First] = 0;
        conditions.Enemies(0x5000, [First, Second]);
        units[First] = 0x2;
        conditions.Observe(Hit(First, BattleSide.Unknown));
        conditions.Observe(Hit(Second));

        Assert.Empty(Said());
    }

    [Fact]
    public void TwoNewBitsAreSaidLowestFirst()
    {
        var conditions = Make(new Dictionary<int, string> { [0x4] = "Test Sleep" });
        units[Second] = 0;
        conditions.Enemies(0x5000, [Second]);
        units[Second] = 0x4 | 0x1;
        conditions.Observe(Hit(Second));

        Assert.Equal(["Enemy b0, new condition 0", "Enemy b0, Test Sleep"], Said());
    }

    [Fact]
    public void TheGamesConditionFileNamesABitByItsTablePosition()
    {
        var conditions = new NewConditions(units, announcer, _ => "Enemy")
        {
            Name = new ConditionNames(ConditionNamesTests.Kept()).Name,
        };
        units[First] = 0;
        conditions.Enemies(0x5000, [First]);
        // Ids 1 and 7 of the game's table: the file's positions 0 and 6.
        units[First] = 0x1 | 0x1000;
        conditions.Observe(Hit(First));

        Assert.Equal(["Enemy, Test Poison", "Enemy, Test Condition 6"], Said());
    }

    private sealed class ConditionBits : Dictionary<long, int>, IBattleUnits
    {
        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => TryGetValue(record, out var bits) ? bits : null;
    }
}
