using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The enemy HP keys in a battle (#631, #767; the maintainer's decision of 2026-11-23): the next and previous
/// keys (<c>keys.battle.enemyNextKey</c> and <c>enemyPreviousKey</c>, K and J) step through the enemies this battle has
/// hit, in the order <see cref="HitLines"/> numbers them, and say the one stepped to by name when the target cursor
/// gave one, its bar in eighths ("Feral Hundo, about 4 eighths left", <see cref="Line"/>); the all-enemies key
/// (<c>enemyHpKey</c>, L) says every one in a line ("First enemy, full. Second enemy, about 1 eighth left"). On the pad, <c>enemyHoldButtons</c> (LB) held with the next, previous and
/// all-enemies buttons (D-pad Down, Up and Left) does the same, mirroring the field list. <see cref="Keyboard"/> and
/// <see cref="Pad"/> are separate controls, so each can wait for its own by-ear check. Each key acts as
/// <see cref="ScopedKey"/> does in a battle: pressed alone in a battle it is hidden from the game, elsewhere it reaches it; a chord
/// hides only its D-pad button, and the shoulder taps hold LB back (#811, <see cref="HeldShoulders"/>). A step keeps to the enemy, not its place, so a newly hit enemy doesn't move it, and a
/// battle's end forgets it. The wiring puts these after the menu controls, which take a key first while a battle list
/// is shown.</summary>
/// <remarks>The design is the targeted enemy's HP alone, but which enemy is targeted is <c>[NEEDS VERIFICATION]</c>:
/// the target cursor has no cursor manager and is told its slot only through a virtual call
/// (docs/findings/battle-target-cursor-index-static.md), and how a slot maps to a hit's unit record isn't known. Until
/// it is, the keys step through the known enemies, and each all-enemies press is logged (Debug builds) with each
/// enemy's record address, to match against a target read in the next session. With <see cref="ListOn"/> (#750, the
/// maintainer's decision of 2026-11-23 on #253) the keys take in every enemy in the battle's list, hit or not, from the
/// first in the list. With <see cref="TargetOn"/> too (#253), a step after the target cursor moves says the enemy it is
/// on, and the all-enemies key starts from it; with no target in this battle they start from the first.</remarks>
[FeatureSetting<BattleFeature>(
    BattleFeature.BattleHits, BattleFeature.BattleEnemyKeys, BattleFeature.BattleEnemyPad,
    BattleFeature.BattleEnemyList, BattleFeature.BattleEnemyTarget, BattleFeature.BattleEnemyLooks)]
public sealed class BattleEnemyHp
{
    private const string NoEnemy = "No enemy hit yet";

    private readonly Func<BattleBindings> bindings;
    private readonly IBattleScene scene;
    private readonly HitLines hits;
    private readonly IAnnouncer announcer;
    private readonly Action<string>? log;
    private readonly Lock gate = new();
    private long? current;
    private long currentBattle;
    private long stepMoves;

    /// <summary>The keys on the bindings in force, read on each input read (#661); <paramref name="log"/> hears each
    /// all-enemies press's candidate fields, or null for none.</summary>
    public BattleEnemyHp(
        Func<BattleBindings> bindings, HitLines hits, IBattleScene scene, IAnnouncer announcer,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        this.bindings = bindings;
        this.scene = scene;
        this.hits = hits;
        this.announcer = announcer;
        this.log = log;
        Keyboard = new ChainedControls(
            new ChainedControls(
                new ScopedKey(() => 0, () => bindings().EnemyNextKey, scene.InBattle, () => Step(1)),
                new ScopedKey(() => 0, () => bindings().EnemyPreviousKey, scene.InBattle, () => Step(-1))),
            new ScopedKey(() => 0, () => bindings().EnemyHpKey, scene.InBattle, All));
        Pad = new ChainedControls(
            new ChainedControls(
                Chord(bindings, b => b.EnemyNextButton, scene, () => Step(1)),
                Chord(bindings, b => b.EnemyPreviousButton, scene, () => Step(-1))),
            Chord(bindings, b => b.EnemyHpButton, scene, All));
        Look = new ScopedKey(() => 0, () => bindings().EnemyLookKey, scene.InBattle, LookAt);
    }

    /// <summary>The look key, I by default (#699): says what <see cref="Looks"/> gives for the enemy the next and
    /// previous keys are on, else the targeted one, else the first, without moving them.</summary>
    public IInputControls Look { get; }

    /// <summary>What the look key says about an enemy (#699); none, so the key says nothing, when null.</summary>
    public Func<ListedEnemy, string>? Looks { get; init; }

    /// <summary>The keyboard's keys, K, J and L by default.</summary>
    public IInputControls Keyboard { get; }

    /// <summary>The pad's chords, LB held with D-pad Down, Up and Left by default.</summary>
    public IInputControls Pad { get; }

    /// <summary>The pad chords' hold for the shoulder taps (#811): in a battle, the hold buttons while any chord is
    /// bound, so LB is kept from the game (which opens Tactics on it) until it's let go; 0 outside one.</summary>
    public int HeldShoulders()
    {
        var b = bindings();
        var bound = b.EnemyHpButton != 0 || b.EnemyNextButton != 0 || b.EnemyPreviousButton != 0;
        return bound && scene.InBattle() ? b.EnemyHoldButtons : 0;
    }

    // The hold buttons with one more, hiding only that one; unbound when that one is.
    private static ScopedKey Chord(
        Func<BattleBindings> bindings, Func<BattleBindings, int> button, IBattleScene scene, Action pressed) =>
        new(
            () => bindings() is var b && button(b) != 0 ? b.EnemyHoldButtons | button(b) : 0,
            () => 0,
            scene.InBattle,
            pressed,
            hide: () => button(bindings()));

    // The enemies the keys step through: every one in the list with ListOn, else those hit.
    private IReadOnlyList<ListedEnemy> Enemies() => ListOn()
        ? hits.AllEnemies()
        : [.. hits.KnownEnemies().Select(enemy => new ListedEnemy(enemy.Label, enemy.Target, enemy.Hp, enemy.HpMax))];

    private void Step(int by)
    {
        var battle = hits.Battle;
        var enemies = Enemies();
        if (enemies.Count == 0)
        {
            Say(NoEnemy);
            return;
        }
        var targeted = Targeted(enemies);
        int next;
        bool firstStep;
        lock (gate)
        {
            var at = current is { } target && currentBattle == battle ? IndexOf(enemies, target) : -1;
            // The first enemy of a run of steps (#664).
            firstStep = at < 0;
            // The cursor moved since the last step (#253): start at its enemy, whichever way the key steps.
            if (targeted is { } cursor && (cursor.Moves != stepMoves || at < 0))
            {
                next = cursor.Index;
                stepMoves = cursor.Moves;
            }
            else
            {
                next = at < 0
                    ? (by > 0 ? 0 : enemies.Count - 1)
                    : ((at + by) % enemies.Count + enemies.Count) % enemies.Count;
            }
            current = enemies[next].Target;
            currentBattle = battle;
        }
        // "n of total" only over the whole list, where the place means something (#750, speech.positions).
        var line = ListOn() && SayPositions(firstStep)
            ? string.Create(CultureInfo.InvariantCulture, $"{Hp(enemies[next])}, {next + 1} of {enemies.Count}")
            : Hp(enemies[next]);
        Say(Affinities?.Invoke(enemies[next]) is { } affinities ? $"{line}, {affinities}" : line);
    }

    /// <summary>What an enemy's affinities add after a step's line (#164), or null for nothing; none when unset.
    /// </summary>
    public Func<ListedEnemy, string?>? Affinities { get; init; }

    // The targeted enemy's place in the list the keys step through, with TargetOn over the whole list only (#253).
    private (int Index, long Moves)? Targeted(IReadOnlyList<ListedEnemy> enemies) =>
        Target is { } target && TargetOn() && ListOn() ? target.In(enemies.Count) : null;

    private void All()
    {
        var listed = Enemies();
        // From the targeted enemy round to the one before it (#253).
        var from = Targeted(listed)?.Index ?? 0;
        var enemies = listed.Skip(from).Concat(listed.Take(from)).ToList();
        log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"enemies={enemies.Count}") + string.Concat(
            enemies.Select(enemy => string.Create(CultureInfo.InvariantCulture,
                $" {enemy.Label} record=0x{enemy.Target:x} hp={enemy.Hp} max={(enemy.HpMax is { } m ? m.ToString(CultureInfo.InvariantCulture) : "?")}{(Units is null ? "" : $" read={Units.Hp(enemy.Target)}")}"))));
        Say(enemies.Count == 0 ? NoEnemy : string.Join(". ", enemies.Select(Hp)));
    }

    private void LookAt()
    {
        if (Looks is not { } looks)
        {
            return;
        }
        var battle = hits.Battle;
        var enemies = Enemies();
        if (enemies.Count == 0)
        {
            Say(NoEnemy);
            return;
        }
        int at;
        long moves;
        lock (gate)
        {
            at = current is { } target && currentBattle == battle ? IndexOf(enemies, target) : -1;
            moves = stepMoves;
        }
        // The cursor moved since the last step (#253): its enemy, as a step would start from.
        if (Targeted(enemies) is { } cursor && (cursor.Moves != moves || at < 0))
        {
            at = cursor.Index;
        }
        Say(looks(enemies[Math.Max(at, 0)]));
    }

    private static int IndexOf(IReadOnlyList<ListedEnemy> enemies, long target)
    {
        for (var i = 0; i < enemies.Count; i++)
        {
            if (enemies[i].Target == target)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Whether the keys take in every enemy in the battle's list, hit or not (#750,
    /// <see cref="BattleFeature.BattleEnemyList"/>); off when unset.</summary>
    public Func<bool> ListOn { get; init; } = () => false;

    /// <summary>Where the target cursor is (#253); none when null.</summary>
    public TargetedEnemy? Target { get; init; }

    /// <summary>Whether the keys start from the targeted enemy (#253, <see cref="BattleFeature.BattleEnemyTarget"/>),
    /// over the whole list only (<see cref="ListOn"/>); off when unset.</summary>
    public Func<bool> TargetOn { get; init; } = () => false;

    /// <summary>Whether a step over the list ends in "n of total" (<c>speech.positions</c>), asked with whether it is
    /// the first of a run of steps; on when unset.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    /// <summary>Reads an enemy's HP before a hit has shown it (#750), for the Debug log only, as no maximum is read for
    /// it; none when null.</summary>
    public IBattleUnits? Units { get; init; }

    private static string Hp(ListedEnemy enemy) => Line(enemy);

    /// <summary>An enemy's HP line as its bar shows it, never the number, which the game doesn't show sighted players
    /// (the maintainer's decision of 2026-12-04): "Feral Hundo, about 4 eighths left" in the action lines' wording
    /// (<see cref="ActionLines.BarSays"/>), "full", "defeated", "not hit yet" before a hit has shown the maximum, or
    /// "HP not known" when a hit didn't. An enemy not yet hit has no maximum read, so its record's HP alone would be a
    /// number; it isn't said.</summary>
    internal static string Line(ListedEnemy enemy) => (enemy.Hp, enemy.HpMax) switch
    {
        ({ } hp, > 0 and var max) => $"{enemy.Label}, {Bar(hp, max)}",
        (null, _) => $"{enemy.Label}, not hit yet",
        _ => $"{enemy.Label}, HP not known",
    };

    /// <summary>A bar's level: "defeated" at 0, "full" at the maximum, else <see cref="ActionLines.BarSays"/>.</summary>
    internal static string Bar(int hp, int max) => hp <= 0
        ? "defeated"
        : hp >= max
            ? "full"
            : ActionLines.BarSays(ActionLines.Steps(hp, max));

    private void Say(string text) => announcer.Announce(new Announcement(text, Interrupt: true));
}
