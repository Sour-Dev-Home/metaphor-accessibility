using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The battle's "tell me more" key (#1037, the maintainer's decision of 2026-12-19): F3 in a battle says what
/// the enemy looks like, as the look key I does: the enemy the steps are on, else the targeted one, else the first. A
/// dialogue window holding a message keeps F3 for the dialogue's details key, and outside a battle it reaches the game.
/// Made-up enemies.</summary>
[Trait("Category", "Unit")]
public sealed class BattleMoreKeyTests
{
    private const int F3 = 0x72;
    private const int KeyK = 0x4B;

    private readonly RecordingAnnouncer announcer = new();
    private readonly Scene scene = new() { On = true };
    private readonly HitLines hits;
    private readonly BattleEnemyHp enemies;
    private readonly BattleMoreKey more;

    public BattleMoreKeyTests()
    {
        hits = new HitLines(new SilentAnnouncer(), new ManualTime(), _ => null);
        enemies = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, announcer)
        {
            Looks = enemy => $"look at {enemy.Label}",
        };
        more = new BattleMoreKey(enemies, () => BattleBindings.Default.DetailsKey, scene.InBattle);
        hits.Observe(new BattleHit(0xa0, -360, 840, 1, BattleSide.Enemy, HpMax: 1200));
        hits.Observe(new BattleHit(0xb0, -10, 50, 1, BattleSide.Enemy));
    }

    [Fact]
    public void TheDetailsKeyIsF3()
    {
        Assert.Equal(F3, BattleBindings.Default.DetailsKey);
    }

    [Fact]
    public void F3LooksAtTheFirstEnemyThenAtTheOneTheStepsAreOn()
    {
        Press();
        enemies.Keyboard.Keys([KeyK]);
        enemies.Keyboard.Keys([]);
        enemies.Keyboard.Keys([KeyK]);
        enemies.Keyboard.Keys([]);
        Press();

        Assert.Equal(
            ["look at First enemy", "First enemy, about 6 eighths left", "Second enemy, HP not known",
                "look at Second enemy"],
            Said());
    }

    [Fact]
    public void WithADialogueMessageUpF3IsLeftToTheDialogue()
    {
        more.WindowRead(0x1234);

        Assert.Equal([F3], more.Keys([F3]));
        more.Keys([]);
        more.WindowRead(0);
        Press();

        Assert.Equal(["look at First enemy"], Said());
    }

    [Fact]
    public void OutsideABattleF3ReachesTheGameAndThePadIsUntouched()
    {
        scene.On = false;

        Assert.Equal([F3], more.Keys([F3]));
        Assert.Equal(0x0004, more.Pad(0, 0x0004, made: true));
        Assert.Empty(Said());
    }

    // The look's own key and chord go through it too, as the module adds only it (#1037).
    [Fact]
    public void TheLookKeyAndChordStillLook()
    {
        Assert.Empty(more.Keys([BattleBindings.KeyI]));
        more.Keys([]);
        Assert.Equal(0x0400, more.Pad(0, 0x0400 | 0x1000, made: true));

        Assert.Equal(["look at First enemy", "look at First enemy"], Said());
    }

    // F3 pressed and let go: hidden from the game.
    private void Press()
    {
        Assert.Empty(more.Keys([F3]));
        more.Keys([]);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }

    // #2407: period, the details key's second key.
    [Fact]
    public void PeriodLooksAsF3Does()
    {
        var second = new BattleMoreKey(
            enemies, () => BattleBindings.Default.DetailsKey, scene.InBattle,
            () => BattleBindings.Default.DetailsSecondKey);

        Assert.Empty(second.Keys([0xBE]));

        Assert.Equal(["look at First enemy"], Said());
    }

    // #2407: period, the details key's second key.
    [Fact]
    public void PeriodLooksAsF3Does()
    {
        var second = new BattleMoreKey(
            enemies, () => BattleBindings.Default.DetailsKey, scene.InBattle,
            () => BattleBindings.Default.DetailsSecondKey);

        Assert.Empty(second.Keys([0xBE]));

        Assert.Equal(["look at First enemy"], Said());
    }
}
