using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>An enemy's buffs, debuffs and ailments on the enemy keys and the look key (#164), read from its unit record
/// as a party member's are (docs/findings/battle-enemy-unit-record-shares-the-party-layout-static.md). Made-up records
/// and words only.</summary>
[Trait("Category", "Unit")]
public sealed class EnemyStatusTests
{
    private const int KeyK = 0x4B;
    private const long First = 0xa0;
    private const long Second = 0xb0;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Units units = new();
    private readonly HitLines hits = new(new SilentAnnouncer(), new ManualTime(), _ => null);

    private static string? Named(int bit) => bit == 0x1 ? "Poison" : null;

    private EnemyStatus Status(bool on = true) => new(units, Named) { On = () => on };

    private static ListedEnemy Enemy(long record) => new("First enemy", record, 50, 60);

    [Fact]
    public void ItSaysTheBuffsThenTheAilmentsButNotTheKnockOut()
    {
        units.Bits[First] = 0x1 | 0x4 | UnitStatusWords.KnockedOutBit;
        units.Stages[First] = UnitBuffs.From([0, unchecked((byte)-1), 0, 0, 0, 2, 0, 0]);

        Assert.Equal("Defence down, 2 turns, Poison, condition 2", Status().Says(Enemy(First)));
    }

    [Fact]
    public void ItSaysNothingWhenOffUnreadOrClear()
    {
        units.Bits[First] = 0x1;
        units.Bits[Second] = UnitStatusWords.KnockedOutBit;

        Assert.Null(Status(on: false).Says(Enemy(First)));
        Assert.Null(Status().Says(Enemy(0xc0)));
        Assert.Null(Status().Says(Enemy(Second)));
    }

    [Fact]
    public void AStepSaysTheConditionsAfterTheHpAndBeforeTheAffinities()
    {
        units.Bits[Second] = 0x1;
        var keys = new BattleEnemyHp(() => BattleBindings.Default, hits, new Fighting(), announcer)
        {
            Conditions = Status().Says,
            Affinities = _ => "weak to Fire",
        };
        hits.Observe(new BattleHit(First, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        hits.Observe(new BattleHit(Second, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        Press(keys.Keyboard, KeyK);
        Press(keys.Keyboard, KeyK);

        Assert.Equal(
            ["First enemy, about 7 eighths left, weak to Fire",
                "Second enemy, about 7 eighths left, Poison, weak to Fire"],
            announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheLookKeySaysTheConditionsAsASentenceAfterTheDescription()
    {
        units.Bits[First] = 0x1;
        var keys = new BattleEnemyHp(() => BattleBindings.Default, hits, new Fighting(), announcer)
        {
            Conditions = Status().Says,
            Looks = enemy => $"{enemy.Label}. A grey slime.",
        };
        hits.Observe(new BattleHit(First, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        hits.Observe(new BattleHit(Second, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        Press(keys.Look, BattleBindings.KeyI);
        Press(keys.Keyboard, KeyK);
        Press(keys.Keyboard, KeyK);
        Press(keys.Look, BattleBindings.KeyI);

        Assert.Equal("First enemy. A grey slime. Poison", announcer.Said[0].Text);
        Assert.Equal("Second enemy. A grey slime.", announcer.Said[^1].Text);
    }

    [Theory]
    [InlineData("A grey slime!", "A grey slime! Poison")]
    [InlineData("A grey slime", "A grey slime. Poison")]
    [InlineData("", "Poison")]
    public void TheLookLineEndsItsSentenceOnceBeforeTheConditions(string look, string said)
    {
        units.Bits[First] = 0x1;
        var keys = new BattleEnemyHp(() => BattleBindings.Default, hits, new Fighting(), announcer)
        {
            Conditions = Status().Says,
            Looks = _ => look,
        };
        hits.Observe(new BattleHit(First, -10, 50, 1, BattleSide.Enemy, HpMax: 60));

        Press(keys.Look, BattleBindings.KeyI);

        Assert.Equal(said, announcer.Said[0].Text);
    }

    private static void Press(Metaphor.Core.Input.IInputControls controls, int key)
    {
        controls.Keys([key]);
        controls.Keys([]);
    }

    private sealed class Fighting : IBattleScene
    {
        public bool InBattle() => true;
    }

    private sealed class Units : IBattleUnits
    {
        public Dictionary<long, int> Bits { get; } = [];

        public Dictionary<long, UnitBuffs?> Stages { get; } = [];

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? Conditions(long record) => Bits.TryGetValue(record, out var bits) ? bits : null;

        public UnitBuffs? Buffs(long record) => Stages.GetValueOrDefault(record);
    }
}
