using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The details key follows the target the mod says (#1725, by-ear run 5 of 2026-12-06): the target lines came
/// from the enemy name the game fetches (<see cref="TargetNames"/>), not the cursor hook, so the key said "No enemy
/// selected" after "Sword…, 2 of 3". Here the run's order is replayed through the same wiring as the battle module.
/// Made-up names and records.</summary>
[Trait("Category", "Unit")]
public sealed class TargetSpeechFeedsDetailsTests
{
    private const int EnemyFirst = 150;
    private const int KeyJ = 0x4A;
    private const int KeyK = 0x4B;
    private static readonly string[] Names = ["Spear Foe", "Sword Foe", "Bow Foe"];
    private static readonly long[] Records = [0xA0, 0xB0, 0xC0];

    private readonly RecordingAnnouncer keys = new();
    private readonly RecordingAnnouncer targetLines = new();
    private readonly StepClock clock = new();
    private readonly HitLines hits;
    private readonly TargetedEnemy target;
    private readonly TargetNames names;
    private readonly BattleEnemyHp enemyHp;
    private long now = 150_000;

    public TargetSpeechFeedsDetailsTests()
    {
        hits = new HitLines(new RecordingAnnouncer(), new ManualTime(), _ => null) { ListOn = () => true };
        target = new TargetedEnemy(hits);
        var serials = new MessageSerials([new SerialRange(MessageSerials.EnemyNames, EnemyFirst, Names.Length)]);
        serials.Observe(new MessageFileCompiled("EN/message/EnemyName.msg", 19, string.Join("\n\n",
            Names.Select((text, at) => $"//--------\n@EnemyName_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));
        var scene = new Scene();
        names = new TargetNames(
            serials, new TextCleaner(TextCleanerRules.None), scene,
            new WaitingLine(targetLines, new Progress(), clock), () => now)
        {
            Battle = () => hits.Battle,
            UnitPosition = unit => TargetNames.PlaceOf(hits.AllEnemies(), unit),
            Resolved = hits.NameEnemyAt,
            Targeted = target.Named,
        };
        enemyHp = new BattleEnemyHp(() => BattleBindings.Default, hits, scene, keys)
        {
            ListOn = () => true,
            Target = target,
            TargetOn = () => true,
            Name = BattleEnemyHp.Names(hits.NameOf, hits.AllEnemies, _ => null),
        };
        hits.Enemies(0x5000, Records);
    }

    private string PressK()
    {
        enemyHp.Keyboard.Keys([KeyK]);
        enemyHp.Keyboard.Keys([]);
        return keys.Said[^1].Text;
    }

    // One target move: the name fetched with the enemy's record on the stack, a while after the last.
    private void Targets(int enemy)
    {
        now += 900;
        clock.Advance(PacedBackend.Settle);
        names.Observe(new SerialResolved(EnemyFirst + enemy, TargetNames.NameFlags, Records[enemy]));
    }

    [Fact]
    public void RunFivesOrderSaysTheTargetSaidLast()
    {
        Assert.Equal("No enemy selected", PressK());

        Targets(0);
        Targets(1);

        Assert.Equal("Sword Foe, not hit yet, 2 of 3", PressK());

        Targets(2);

        Assert.Equal("Bow Foe, not hit yet, 3 of 3", PressK());
    }

    // With battleEnemyTarget on, the previous key starts from the target said too, as from the cursor's (#253).
    [Fact]
    public void ThePreviousKeyStartsFromTheTargetSaid()
    {
        Targets(2);

        enemyHp.Keyboard.Keys([KeyJ]);
        enemyHp.Keyboard.Keys([]);

        Assert.Equal("Bow Foe, not hit yet, 3 of 3", keys.Said[^1].Text);
    }

    // A cursor report after the target said takes over, the later source standing.
    [Fact]
    public void ACursorReportAfterTheTargetSaidTakesOver()
    {
        Targets(1);
        target.Focused(0x9000, 2);

        // Never said by name, so its place names it.
        Assert.Equal("Third enemy, not hit yet, 3 of 3", PressK());
    }

    [Fact]
    public void ANewBattleStartsWithNoEnemySelected()
    {
        Targets(1);
        hits.Enemies(0x6000, Records);

        Assert.Equal("No enemy selected", PressK());
    }

    private sealed class Scene : IBattleScene
    {
        public bool InBattle() => true;
    }
}
