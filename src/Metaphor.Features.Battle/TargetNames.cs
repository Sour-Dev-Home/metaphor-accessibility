using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says the battle target by name (#253): each time the game fetches an enemy's name from the enemy names file
/// with flags 8 in a battle, that name and its place ("Sword Foe, 2 of 3"), queued and never cutting speech; a newer move
/// replaces a name still waiting, and a name fetched with the target unchanged (a menu opening) is not said; with the
/// speech policy on, the line's <see cref="WaitingLine.PassOn"/> lets a move cut the target line being said (#1448). A
/// skill that covers several enemies fetches each one's name in one burst, said together, a name twice in a burst once.
/// Safe to call from several threads.</summary>
/// <remarks>The maintainer's message logs on build 548ddc95 (Steam 18330018), sessions 2026-12-01b and 2026-12-01c
/// (docs/findings/battle-target-name-fetch-logged.md): each logged fetch on a target move was the enemy the press led to,
/// in the move's own millisecond (14 of 27 moves logged; the log drops repeats within 2 s), and the battle also fetched an
/// enemy name when the command menu came back; that this is the current target is <c>[NEEDS VERIFICATION]</c>. The
/// place comes from the enemy record nearest on the fetch's stack when the hook found one
/// (docs/findings/battle-target-unit-on-the-name-fetch-stack.md, <c>[NEEDS VERIFICATION]</c>), else from the one enemy
/// of that name, and is left out when two share it.
/// Ally targets, and whether anything else in a battle fetches enemy names with flags 8, are
/// <c>[NEEDS VERIFICATION]</c> by ear, so this is a testing setting.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleTargetSpeech)]
public sealed class TargetNames : ISerialResolveObserver
{
    /// <summary>The flags the battle fetches the target's name with.</summary>
    public const int NameFlags = 8;

    /// <summary>How long after a name another counts as the same burst: one skill's targets came in one millisecond.
    /// </summary>
    public const long BurstMilliseconds = 50;

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IBattleScene scene;
    private readonly WaitingLine line;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    private readonly HashSet<int> burst = [];
    private readonly HashSet<(int Index, int Count)> burstPlaces = [];
    private long burstAt = long.MinValue / 2;
    private int burstFetches;
    private long battleSeen;
    private int? lastSerial;
    private (int Index, int Count)? lastPlace;
    private bool skipBurst;

    /// <summary>Names from <paramref name="serials"/> said through <paramref name="line"/> while
    /// <paramref name="scene"/> is a battle, timed by <paramref name="millisecondsNow"/>.</summary>
    public TargetNames(
        MessageSerials serials, TextCleaner cleaner, IBattleScene scene, WaitingLine line, Func<long> millisecondsNow)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        this.serials = serials;
        this.cleaner = cleaner;
        this.scene = scene;
        this.line = line;
        this.millisecondsNow = millisecondsNow;
    }

    /// <summary>Whether a target is said: the target speech setting; on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Wants fetches only while on, so the hook reads nothing for it otherwise.</summary>
    public bool Listening => On();

    /// <summary>Says an enemy name fetched with <see cref="NameFlags"/> in a battle.</summary>
    public void Observe(SerialResolved resolve)
    {
        // The cheap checks first: the game fetches messages from about 250 places, and the scene read is a memory read.
        if (resolve.Flags != NameFlags || !serials.InFile(resolve.Serial, MessageSerials.EnemyNames) || !On() ||
            !scene.InBattle())
        {
            return;
        }
        var now = millisecondsNow();
        // Where the enemy stands in the "First enemy" order: by the unit the fetch held when it is listed, which tells
        // same-named enemies apart, else when its name tells it from the rest.
        var byUnit = resolve.Unit != 0 ? UnitPosition(resolve.Unit) : null;
        var byName = PositionOf(resolve.Serial);
        var standing = Standing();
        var skillTakesAll = TargetsAll();
        int? all;
        (int Index, int Count)? place;
        bool first;
        bool firstOfBattle;
        lock (gate)
        {
            var battleNow = Battle();
            if (battleNow != battleSeen)
            {
                battleSeen = battleNow;
                lastSerial = null;
            }
            firstOfBattle = lastSerial is null;
            first = now - burstAt > BurstMilliseconds;
            if (first)
            {
                burst.Clear();
                burstPlaces.Clear();
                skipBurst = false;
                burstFetches = 0;
            }
            burstAt = now;
            burstFetches++;
            // Same-named enemies share a serial, so their burst never names each (#1486): a skill whose table record
            // takes every enemy (TargetsAll) with a burst of as many fetches as stand is that skill's confirm. Slam
            // Shatter's fetched four names for three enemies, a cursor move one (the +0xC finding). Said once,
            // in place of the burst's names, for a fetch the burst would otherwise drop (a repeat, or after a first fetch
            // taken for a menu opening); a new name still goes through below, its place told.
            if (skillTakesAll && standing > 1 && burstFetches == standing && burst.Count < standing &&
                (skipBurst || burst.Contains(resolve.Serial)))
            {
                skipBurst = true;
                all = standing;
                place = null;
                lastSerial = resolve.Serial;
                lastPlace = null;
            }
            else
            {
                if (skipBurst || !burst.Add(resolve.Serial))
                {
                    return;
                }
                // A burst naming every enemy standing is a skill on them all (#1486; the target-name finding: a skill
                // that covers every enemy fetches all their names in one millisecond): one line for the lot.
                // A new name as the fetch that reaches the count, for a skill on every enemy, says it too (two
                // same-named enemies and one other, fetched A, A, B).
                all = (burst.Count > 1 && burst.Count == standing) ||
                    (skillTakesAll && standing > 1 && burstFetches == standing)
                        ? standing
                        : null;
                // A later fetch of a burst found the first's record nearest on its stack (#1448, the 2026-12-03 Debug
                // log), so a place already said in the burst is not this enemy's: its name's place stands in, or none.
                place = Untaken(byUnit) ?? Untaken(byName);
                if (place is { } taken)
                {
                    burstPlaces.Add(taken);
                }
                // A name fetched as a menu opens, with the target where it was, is not a move (#253). Enemies sharing a
                // name share the serial, so only a known place tells them apart: with none, the name is said.
                if (first && place is not null && lastSerial == resolve.Serial && lastPlace == place)
                {
                    skipBurst = true;
                    return;
                }
                lastSerial = resolve.Serial;
                lastPlace = place;
            }
        }
        if (serials.TextOf(resolve.Serial, cleaner) is not { Length: > 0 } name)
        {
            return;
        }
        if (place is var (at, _))
        {
            Resolved?.Invoke(at, name);
            if (first && all is null)
            {
                Targeted?.Invoke(at);
            }
        }
        // The action's start line names it (#1709): "all enemies" in place of a burst's names.
        Aimed?.Invoke(all is null ? name : "all enemies", first || all is not null);
        if (all is { } every)
        {
            // In place of the burst's names said or waiting: "All 3 enemies".
            line.Replace(string.Create(CultureInfo.InvariantCulture, $"All {every} enemies"));
            return;
        }
        if (place is var (index, count) && SayPositions(firstOfBattle))
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{name}, {index + 1} of {count}");
        }
        // Never interrupting: the name waits for the speech to end, and a newer move replaces it while it waits.
        if (first)
        {
            line.Replace(name);
        }
        else
        {
            line.Append(name);
        }
    }

    // Under the gate: the place unless a name of this burst was said with it.
    private (int Index, int Count)? Untaken((int Index, int Count)? place) =>
        place is { } at && !burstPlaces.Contains(at) ? at : null;

    /// <summary>The battle the last name was said in, so a new battle says its first target (#253); none counts as
    /// one battle.</summary>
    public Func<long> Battle { get; init; } = () => 0;

    /// <summary>The enemy named by a name serial: its zero-based place and the count in the battle's enemy order, or
    /// null when its name fits no one enemy.</summary>
    public Func<int, (int Index, int Count)?> PositionOf { get; init; } = _ => null;

    /// <summary>The enemy whose record is the unit the hook found on the fetch's stack
    /// (<see cref="SerialResolved.Unit"/>): its zero-based place and the count in the battle's enemy order, or null when
    /// it isn't listed. That this unit is the target is <c>[NEEDS VERIFICATION]</c> by ear
    /// (docs/findings/battle-target-unit-on-the-name-fetch-stack.md).</summary>
    public Func<long, (int Index, int Count)?> UnitPosition { get; init; } = _ => null;

    /// <summary>The zero-based place of the enemy whose record is <paramref name="unit"/> among
    /// <paramref name="enemies"/>, with their count, or null when none is.</summary>
    public static (int Index, int Count)? PlaceOf(IReadOnlyList<ListedEnemy> enemies, long unit)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        for (var at = 0; unit != 0 && at < enemies.Count; at++)
        {
            if (enemies[at].Target == unit)
            {
                return (at, enemies.Count);
            }
        }
        return null;
    }

    /// <summary>Told of each name said with a known place: the zero-based place and the plain name, for the action
    /// lines' exceptions (#1449, <see cref="EnemyNames"/>). None when null.</summary>
    public Action<int, string>? Resolved { get; init; }

    /// <summary>Told of each move's target with a known place, the first of its burst and not a burst on every enemy:
    /// its zero-based place, for the details key (#1725, <see cref="TargetedEnemy.Named"/>). By-ear run 5 of
    /// 2026-12-06 heard these lines while the cursor hook reported nothing. None when null.</summary>
    public Action<int>? Targeted { get; init; }

    /// <summary>Told of each target said: the plain name, or "all enemies" for a burst on every enemy, and whether it
    /// starts the targets afresh (a new move) or joins a burst's, for the action's start line (#1709,
    /// <see cref="ActionLines.Aimed"/>). None when null.</summary>
    public Action<string, bool>? Aimed { get; init; }

    /// <summary>How many enemies are standing, so a burst naming each of them says "All 3 enemies" (#1486). Enemies
    /// sharing a name share a serial, so their burst never counts up to it: they need <see cref="TargetsAll"/>. Whether
    /// a defeated enemy's name is fetched in such a burst is <c>[NEEDS VERIFICATION]</c>. None (0) when unset.</summary>
    public Func<int> Standing { get; init; } = () => 0;

    /// <summary>Whether the skill being aimed takes every enemy, by its table record
    /// (docs/findings/skill-target-count-from-skill-table.md), so a burst of as many fetches as enemies stand says "All 3
    /// enemies" though their names repeat (#1486). That same-named enemies' names are each fetched in the burst is
    /// <c>[NEEDS VERIFICATION]</c> by ear, as is that no single-target screen (Attack, an item, after an all-target
    /// skill's row was focused) opens with a burst that long. Off when unset.</summary>
    public Func<bool> TargetsAll { get; init; } = () => false;

    /// <summary>Whether the place is said, given that this is the battle's first target; always by default.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;
}
