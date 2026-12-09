using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A condition a hit gives or ends is said (#164, #1273): the hit row's masks, and the unit's condition word as
/// the hit lands against the one seen before; a named bit by its name, an unnamed one by its number while the mapping
/// waits for a by-ear run. Made-up records, bits and names.</summary>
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
        Assert.Contains("target=0xa0 side=Enemy was=0x0 now=0x1 inflicted=0x0 removed=0x0 new=0x1 ended=0x0", log);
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
    public void TheFirstSightAStunAndAKnockOutGivenOrEndedSayNothing()
    {
        var conditions = Make();
        units[First] = 0x8;
        conditions.Observe(Hit(First));
        units[First] = 0x8 | NewConditions.SaidElsewhere;
        conditions.Observe(Hit(First) with { Inflicted = NewConditions.SaidElsewhere });
        units[First] = 0x8;
        conditions.Observe(Hit(First) with { Removed = NewConditions.SaidElsewhere });

        Assert.Empty(Said());
    }

    // #164: Poison Stinger's hits logged the row's +0xC, the conditions a hit takes off, and the unit's word unchanged;
    // the condition a hit gives is the row's +0x8 (docs/findings/battle-hit-row-inflicted-and-removed-conditions-static.md).
    [Fact]
    public void TheConditionTheHitsRowGivesIsSaidOnThatHitEvenAtFirstSight()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });

        Assert.Equal(["Enemy a0, Test Poison"], Said());
        Assert.Contains("target=0xa0 side=Enemy was=0x0 now=0x0 inflicted=0x1 removed=0x0 new=0x1 ended=0x0", log);
    }

    [Fact]
    public void AGivenConditionTheGameWritesAfterThePopupIsNotSaidAgain()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        units[First] = 0x1;
        conditions.Observe(Hit(First));

        Assert.Equal(["Enemy a0, Test Poison"], Said());
    }

    [Fact]
    public void AGivenConditionIsSaidWhenTheUnitsWordCantBeRead()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });

        Assert.Equal(["Enemy a0, Test Poison"], Said());
    }

    // #1273: which condition ended, and on whom.
    [Fact]
    public void AConditionTheHitsRowTakesOffIsSaidAsEndingOnItsUnit()
    {
        var conditions = Make(new Dictionary<int, string> { [0x8000] = "Test Sleep" });
        units[Member] = 0x8000;
        conditions.Observe(Hit(Member, BattleSide.Ally) with { Removed = 0x8000 });
        // The game clears the bit after the popup: not said a second time.
        units[Member] = 0;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Equal(["Test Sleep ends, on Rowan"], Said());
        Assert.Equal(SpeechKind.BattleEvent, announcer.Said[0].Kind);
        Assert.True(announcer.Said[0].Lasting);
    }

    [Fact]
    public void ABitGoneFromTheUnitsWordIsSaidAsEndingByNameOrNumber()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Enemies(0x5000, [First]);
        units[First] = 0x1 | 0x4;
        conditions.Observe(Hit(First));
        units[First] = 0;
        conditions.Observe(Hit(First));

        Assert.Equal(
            ["Enemy a0, Test Poison", "Enemy a0, new condition 2", "Test Poison ends, on Enemy a0",
                "condition 2 ends, on Enemy a0"],
            Said());
    }

    // #1273's reviewer: a member's condition cleared between battles isn't an ending to say on their next battle's hit.
    [Fact]
    public void ANewBattleForgetsAPartyMemberToo()
    {
        var conditions = Make();
        units[Member] = 0x2;
        conditions.Observe(Hit(Member, BattleSide.Ally));
        conditions.Enemies(0x6000, [First]);
        units[Member] = 0;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Empty(Said());
    }

    // #1273's reviewer: a second hit giving a condition the unit already has (a multi-hit poisoning) isn't said again.
    [Fact]
    public void ARowGivingAConditionTheUnitAlreadyHasSaysNothing()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        units[First] = 0x1;
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });

        Assert.Equal(["Enemy a0, Test Poison"], Said());
    }

    // #164: the game writes a given low-byte condition over the one the unit has, and a given 0x7f000 one clears the
    // others of that group (0x3e8810, docs/findings/battle-unit-condition-word-written-after-the-popup-static.md). The
    // pushed-out one ends on that hit, not as a late "ends" on the unit's next hit.
    [Theory]
    [InlineData(0x2, 0x1, "Test Malady ends, on Enemy a0")]
    [InlineData(0x8000, 0x1000, "Test Sleep ends, on Enemy a0")]
    public void AGivenConditionEndsTheOneOfItsGroupItReplaces(int had, int given, string ends)
    {
        var conditions = Make(new Dictionary<int, string>
        {
            [0x1] = "Test Poison",
            [0x2] = "Test Malady",
            [0x1000] = "Test Charm",
            [0x8000] = "Test Sleep",
        });
        units[First] = had;
        conditions.Enemies(0x5000, [First]);
        conditions.Observe(Hit(First) with { Inflicted = given });
        List<string> expected = [$"Enemy a0, {(given == 0x1 ? "Test Poison" : "Test Charm")}", ends];
        Assert.Equal(expected, Said());
        units[First] = given;
        conditions.Observe(Hit(First));

        Assert.Equal(expected, Said());
    }

    // The reviewer: two hits of one action, the word not yet written between them, say the pushed-out one once.
    [Fact]
    public void AReplacedConditionIsSaidEndingOnceAcrossHitsTheWordDoesntShowYet()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison", [0x2] = "Test Malady" });
        units[First] = 0x2;
        conditions.Enemies(0x5000, [First]);
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });

        Assert.Equal(["Enemy a0, Test Poison", "Test Malady ends, on Enemy a0"], Said());
    }

    // The reviewer: a hit knocking the unit out, then one giving a condition before the word shows the knock-out.
    [Fact]
    public void AUnitKnockedOutByAnEarlierHitIsGivenNothingBeforeItsWordShowsIt()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Enemies(0x5000, [First]);
        conditions.Observe(Hit(First) with { Inflicted = 0x80000 });
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });

        Assert.Empty(Said());
    }

    // A row that takes off the knock-out (a revive) gives its conditions; a knock-out's reset clearing Poison isn't
    // said ending on the revive.
    [Fact]
    public void ARevivingRowGivesItsConditionsAndTheKnockOutsClearedOnesSayNothing()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison", [0x2] = "Test Malady" });
        units[Member] = 0x1;
        conditions.Observe(Hit(Member, BattleSide.Ally));
        conditions.Observe(Hit(Member, BattleSide.Ally) with { Inflicted = 0x80000 });
        units[Member] = 0x80000;
        conditions.Observe(Hit(Member, BattleSide.Ally) with { Removed = 0x80000, Inflicted = 0x2 });
        units[Member] = 0x2;
        conditions.Observe(Hit(Member, BattleSide.Ally));

        Assert.Equal(["Rowan, Test Malady"], Said());
    }

    [Fact]
    public void ConditionsOfTheTwoGroupsAreKeptSideBySide()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison", [0x8000] = "Test Sleep" });
        units[First] = 0x1;
        conditions.Enemies(0x5000, [First]);
        conditions.Observe(Hit(First) with { Inflicted = 0x8000 });
        units[First] = 0x8001;
        conditions.Observe(Hit(First));

        Assert.Equal(["Enemy a0, Test Sleep"], Said());
    }

    // 0x3d2540 gives a row's conditions only to a unit not knocked out once the row's removals are done; a knock-out
    // given clears the 0x7f000 group, which the knock-out line covers.
    [Fact]
    public void AKnockedOutUnitIsGivenNothingAndAKnockOutEndsNothingAloud()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison", [0x8000] = "Test Sleep" });
        units[First] = 0x80000;
        units[Second] = 0x8000;
        conditions.Enemies(0x5000, [First, Second]);
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        conditions.Observe(Hit(Second) with { Inflicted = 0x80000 });
        units[Second] = 0x80000;
        conditions.Observe(Hit(Second));

        Assert.Empty(Said());
    }

    // #1273's reviewer: a given condition the unit's word never shows isn't said as ending.
    [Fact]
    public void AGivenConditionTheWordNeverShowsIsNotSaidAsEnding()
    {
        var conditions = Make(new Dictionary<int, string> { [0x1] = "Test Poison" });
        units[First] = 0;
        conditions.Observe(Hit(First) with { Inflicted = 0x1 });
        conditions.Observe(Hit(First));
        conditions.Observe(Hit(First));

        Assert.Equal(["Enemy a0, Test Poison"], Said());
    }

    // #1273's reviewer: with action lines on, an ending goes into its action's line, not ahead of it.
    [Fact]
    public void AnEndingTakenIntoItsActionsLineSaysNothingItself()
    {
        var taken = new List<string>();
        var conditions = new NewConditions(units, announcer, _ => "Rowan")
        {
            Name = mask => mask == 0x8000 ? "Test Sleep" : null,
            InAction = (_, part) =>
            {
                taken.Add(part);
                return true;
            },
        };
        units[Member] = 0x8000;
        conditions.Observe(Hit(Member, BattleSide.Ally) with { Removed = 0x8000 });

        Assert.Empty(Said());
        Assert.Equal(["Test Sleep ends"], taken);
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
