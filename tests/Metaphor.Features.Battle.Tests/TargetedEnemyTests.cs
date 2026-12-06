using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The enemy keys and the targeted enemy (#253, #1725). The next key (K, or its pad chord) says only the enemy
/// the target cursor is on, or was last on this battle, with its HP, place and affinities, never stepping on; "No enemy
/// selected" when the cursor hasn't been on one this battle (the maintainer's decision of 2026-12-06). After the cursor
/// moves, J says the enemy it is on and steps on from there, and L starts from it, behind <c>battleEnemyTarget</c>
/// (the decision of 2026-11-23). All behind <c>battleEnemyList</c>. Made-up records, names and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class TargetedEnemyTests
{
    private const long Package = 0x5000;
    private const long Cursor = 0x9000;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private const int KeyL = 0x4C;

    private readonly RecordingAnnouncer keys = new();
    private readonly HitLines hits;
    private readonly TargetedEnemy target;
    private readonly BattleEnemyHp enemyHp;
    private bool targetOn = true;

    public TargetedEnemyTests()
    {
        hits = new HitLines(new RecordingAnnouncer(), new ManualTime(), _ => null) { ListOn = () => true };
        target = new TargetedEnemy(hits);
        enemyHp = new BattleEnemyHp(() => BattleBindings.Default, hits, new Scene(), keys)
        {
            ListOn = () => true,
            Target = target,
            TargetOn = () => targetOn,
        };
        hits.Enemies(Package, [0xA0, 0xB0, 0xC0]);
    }

    private string LastKey() => keys.Said[^1].Text;

    private void Press(int key) => Press(enemyHp, key);

    private static void Press(BattleEnemyHp on, int key)
    {
        on.Keyboard.Keys([key]);
        on.Keyboard.Keys([]);
    }

    [Fact]
    public void TheNextKeySaysTheTargetedEnemy()
    {
        target.Focused(Cursor, 1);

        Press(KeyK);

        Assert.Equal("Second enemy, not hit yet, 2 of 3", LastKey());
    }

    [Fact]
    public void TheNextKeyPressedAgainSaysTheSameEnemyNeverTheNext()
    {
        target.Focused(Cursor, 1);

        Press(KeyK);
        Press(KeyK);
        Press(KeyK);

        Assert.All(keys.Said, said => Assert.Equal("Second enemy, not hit yet, 2 of 3", said.Text));
    }

    [Fact]
    public void TheNextKeyFollowsTheCursorToItsLastEnemy()
    {
        target.Focused(Cursor, 0);
        Press(KeyK);
        target.Focused(Cursor, 2);

        // Out of the target selection the cursor reports nothing more: its last enemy stands.
        Press(KeyK);

        Assert.Equal("Third enemy, not hit yet, 3 of 3", LastKey());
    }

    [Fact]
    public void TheNextKeySaysTheTargetedEnemysAffinitiesToo()
    {
        var withAffinities = new BattleEnemyHp(() => BattleBindings.Default, hits, new Scene(), keys)
        {
            ListOn = () => true,
            Target = target,
            Affinities = enemy => enemy.Target == 0xB0 ? "weak to Fire" : null,
        };
        target.Focused(Cursor, 1);

        Press(withAffinities, KeyK);

        Assert.Equal("Second enemy, not hit yet, 2 of 3, weak to Fire", LastKey());
    }

    [Fact]
    public void WithNoTargetThisBattleTheNextKeySaysNoEnemySelected()
    {
        Press(KeyK);

        Assert.Equal("No enemy selected", LastKey());
    }

    [Fact]
    public void ASlotPastTheListIsNoEnemySelected()
    {
        target.Focused(Cursor, 7);

        Press(KeyK);

        Assert.Equal("No enemy selected", LastKey());
    }

    [Fact]
    public void ATargetFromTheBattleBeforeCountsAsNone()
    {
        target.Focused(Cursor, 2);
        hits.Enemies(0x6000, [0xD0, 0xE0, 0xF0]);

        Press(KeyK);

        Assert.Equal("No enemy selected", LastKey());
    }

    [Fact]
    public void TheNextKeySaysTheTargetedEnemyWithTheTargetSettingOffToo()
    {
        targetOn = false;
        target.Focused(Cursor, 2);

        Press(KeyK);

        Assert.Equal("Third enemy, not hit yet, 3 of 3", LastKey());
    }

    [Fact]
    public void ThePreviousKeyStartsFromTheTargetedEnemyThenStepsBack()
    {
        target.Focused(Cursor, 2);

        Press(KeyJ);
        Press(KeyJ);

        Assert.Equal("Second enemy, not hit yet, 2 of 3", LastKey());
    }

    [Fact]
    public void ACursorMoveAfterAStepStartsThePreviousKeyAgainFromTheNewTarget()
    {
        target.Focused(Cursor, 0);
        Press(KeyJ);
        Press(KeyJ);

        target.Focused(Cursor, 1);
        Press(KeyJ);

        Assert.Equal("Second enemy, not hit yet, 2 of 3", LastKey());
    }

    [Fact]
    public void TheAllEnemiesKeyStartsFromTheTargetedEnemy()
    {
        target.Focused(Cursor, 1);

        Press(KeyL);

        Assert.Equal("Second enemy, not hit yet. Third enemy, not hit yet. First enemy, not hit yet", LastKey());
    }

    [Fact]
    public void OffTheSettingThePreviousKeyIgnoresTheTarget()
    {
        targetOn = false;
        target.Focused(Cursor, 0);

        Press(KeyJ);

        Assert.Equal("Third enemy, not hit yet, 3 of 3", LastKey());
    }

    // By-ear run 4 (2026-12-06): the cursor had named only the second enemy when the key said "First enemy, ..., 1 of 3"
    // and later "Third enemy, ..., 3 of 3", for enemies with names of their own. Each is named by its table row now.
    [Fact]
    public void TheDetailsNameEveryEnemyByItsRowWhenTheCursorHasNotNamedIt()
    {
        var rows = new Dictionary<long, string> { [0xA0] = "Sword Foe", [0xB0] = "Spear Foe", [0xC0] = "Bow Foe" };
        var named = Named(rows);
        hits.NameEnemyAt(1, "Spear Foe");

        target.Focused(Cursor, 0);
        Press(named, KeyK);
        target.Focused(Cursor, 1);
        Press(named, KeyK);
        target.Focused(Cursor, 2);
        Press(named, KeyK);

        Assert.Equal(
            ["Sword Foe, not hit yet, 1 of 3", "Spear Foe, not hit yet, 2 of 3", "Bow Foe, not hit yet, 3 of 3"],
            keys.Said.Select(said => said.Text));
    }

    [Fact]
    public void AfterTheBattleEndsTheNextKeySaysNoEnemySelected()
    {
        target.Focused(Cursor, 1);
        hits.BattleOver();
        hits.Enemies(0x6000, [0xD0, 0xE0, 0xF0]);

        Press(KeyK);

        Assert.Equal("No enemy selected", LastKey());
    }

    [Fact]
    public void ThePreviousKeyGoesOnFromTheDetailsEnemy()
    {
        target.Focused(Cursor, 1);
        Press(KeyK);

        Press(KeyJ);

        Assert.Equal("First enemy, not hit yet, 1 of 3", LastKey());
    }

    [Fact]
    public void OffTheListTheRowNamesAreNotUsed()
    {
        var offList = new BattleEnemyHp(() => BattleBindings.Default, hits, new Scene(), keys)
        {
            Name = BattleEnemyHp.Names(hits.NameOf, hits.AllEnemies, _ => "Sword Foe"),
        };
        hits.Observe(new BattleHit(0xA0, -100, 900, 1, BattleSide.Enemy, HpMax: 1000));

        Press(offList, KeyK);

        Assert.DoesNotContain("Sword Foe", LastKey(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCursorsNameWinsOverTheRows()
    {
        var named = Named(new Dictionary<long, string> { [0xA0] = "Foe" });
        hits.NameEnemyAt(0, "Sword Foe");
        target.Focused(Cursor, 0);

        Press(named, KeyK);

        Assert.Equal("Sword Foe, not hit yet, 1 of 3", LastKey());
    }

    [Fact]
    public void ARowNameTwoEnemiesShareKeepsThePlace()
    {
        var named = Named(new Dictionary<long, string> { [0xA0] = "Sword Foe", [0xB0] = "Sword Foe" });
        target.Focused(Cursor, 0);

        Press(named, KeyK);

        Assert.Equal("First enemy, not hit yet, 1 of 3", LastKey());
    }

    private BattleEnemyHp Named(Dictionary<long, string> rows) =>
        new(() => BattleBindings.Default, hits, new Scene(), keys)
        {
            ListOn = () => true,
            Target = target,
            Name = BattleEnemyHp.Names(
                hits.NameOf, hits.AllEnemies, enemy => rows.TryGetValue(enemy.Target, out var row) ? row : null),
        };

    private sealed class Scene : IBattleScene
    {
        public bool InBattle() => true;
    }
}
