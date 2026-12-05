using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>A sound played before a hit's number, by the target's side (#631: the maintainer's sound cues, built as
/// their own feature). This feature only calls it.</summary>
public interface IHitCue
{
    void Before(BattleSide side);
}

/// <summary>An enemy this battle has hit, as <see cref="HitLines"/> labels it, with the HP it had left and its max HP
/// (null when unread) at its last hit, and its record address, an identity only.</summary>
public sealed record KnownEnemy(string Label, int Hp, int? HpMax, long Target);

/// <summary>An enemy this battle knows (#750), hit or not: its label, record address (an identity only), and the HP its
/// last hit left and its max HP, each null when no hit has shown it.</summary>
public sealed record ListedEnemy(string Label, long Target, int? Hp, int? HpMax);

/// <summary>Says each target a battle action hits as the hit lands (#247, #738; the maintainer's call of 2026-11-22): a
/// party member as "name damage" ("Strohl 30", "Hulkenberg 12 healed"), an enemy as "Enemy, 52", given an ordinal by
/// the order the battle first hit them when it has hit more than one ("Second enemy, 52"; a label never ends in a digit
/// before the number, since "Ally 1 141" sounds like 1141). Never the HP left (the details key says it), no summary
/// afterwards, and no line for a hit with no HP change. Only hits whose popup carries a number are said. Safe to call
/// from several threads.</summary>
/// <remarks>
/// <para>No safe read of a unit's name is known yet: a party member is named by <c>memberName</c> when it knows its unit
/// number, else "First ally" and so on by slot; an enemy is "Enemy", or the name the target cursor gave it this battle
/// (<see cref="NameEnemyAt"/>) when no other enemy of the battle shares it ("Feral Hundo, 52"). Without the enemy list an enemy's ordinal
/// is the order it was first hit, and is the one it has when the hit lands.</para>
/// <para>The game gives no "battle over" signal the mod reads, so a battle ends at a long quiet gap
/// (<see cref="BattleGapMilliseconds"/>), which forgets its enemies; the length is a guess to check by ear. Leaving the battle scene ends one sooner
/// (<see cref="BattleEnds"/>, #750).</para>
/// <para>With <see cref="ListOn"/> (#750, <see cref="BattleFeature.BattleEnemyList"/>) the battle package's enemy list
/// (<see cref="Enemies(long, IReadOnlyList{long})"/>) sets the ordinals from the battle's start, in list order, or with
/// <see cref="ScreenOrderOn"/> (#1447) left to right by each enemy's world X, which ran left to right in one fight
/// (docs/findings/battle-enemy-screen-x-on-the-unit.md; other fights <c>[NEEDS VERIFICATION]</c>). With
/// <see cref="NumbersOnly"/> (#855, <see cref="BattleChoices.HitSpeech"/>) a hit says its number alone and
/// <see cref="SlotCue"/> marks whose it was by side and place. With <see cref="ActionsOn"/> (#1449) each hit goes
/// to <see cref="Actions"/>, which says the action's hits as one line once it ends.</para>
/// </remarks>
[FeatureSetting<BattleFeature>(
    BattleFeature.BattleHits, BattleFeature.BattleOutcomes, BattleFeature.BattleEnemyList,
    BattleFeature.BattleHitStyle, BattleFeature.BattleScreenOrder)]
public sealed class HitLines : IBattleHitObserver, IBattleEnemyObserver
{
    /// <summary>The party's slots, the count a party member's <see cref="SlotCue"/> is placed among.</summary>
    public const int PartySlots = 4;

    /// <summary>How far left or right the first and last place sound: not fully, so one ear never hears it alone.
    /// </summary>
    public const double WidestPan = 0.8;

    /// <summary>Where place <paramref name="index"/> of <paramref name="count"/> sounds, from -<see cref="WidestPan"/>
    /// (the first) to +<see cref="WidestPan"/> (the last) in even steps; the centre when there is one place.</summary>
    public static double Pan(int index, int count) => count <= 1
        ? 0
        : -WidestPan + 2 * WidestPan * Math.Clamp(index, 0, count - 1) / (count - 1);

    /// <summary>How long the same hit told again is taken as the same one.</summary>
    public const long RepeatMilliseconds = 500;

    /// <summary>How long without a hit before the next hit starts a new battle.</summary>
    public const long BattleGapMilliseconds = 180_000;

    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Func<int, string?> memberName;
    private readonly IHitCue? cue;
    private readonly Func<bool> outcomesOn;
    private readonly RepeatGate repeats;
    private readonly Lock gate = new();
    private readonly List<long> enemies = [];
    private readonly Dictionary<long, (int Hp, int? HpMax)> enemyHp = [];
    // Each enemy's place on screen from the left (#1447), from the battle's enemy list; empty when unread.
    private readonly Dictionary<long, int> screenPlaces = [];
    private long lastHit = long.MinValue / 2;
    private long battle;
    private SpeechSet? hits;
    private long hitsBattle;
    // The package the enemy list came from, 0 for none this battle.
    private long listPackage;

    /// <summary>Whether the enemy list numbers the enemies (<see cref="BattleFeature.BattleEnemyList"/>); off when
    /// unset.</summary>
    public Func<bool> ListOn { get; init; } = () => false;

    /// <summary>Whether a critical or weak hit says so after its number (<see cref="BattleFeature.BattleHitStyle"/>,
    /// #695); off when unset.</summary>
    public Func<bool> StyleOn { get; init; } = () => false;

    /// <summary>Whether a hit says its number alone (<see cref="BattleChoices.HitSpeech"/>); off when unset.
    /// </summary>
    public Func<bool> NumbersOnly { get; init; } = () => false;

    /// <summary>Whether <see cref="SlotCue"/> plays before a hit's line (#664, both: the whole line with the placed
    /// sound); <see cref="NumbersOnly"/> when unset.</summary>
    public Func<bool>? PlaceSound { get; init; }

    /// <summary>Played before a hit's line when <see cref="PlaceSound"/> is on: the target's side, its place from 0 (an enemy's in the list,
    /// a party member's slot) and how many places there are. Null plays nothing.</summary>
    public Action<BattleSide, int, int>? SlotCue { get; init; }

    /// <summary>The battle package's enemy list (#750): a new package starts a new battle with these enemies in list
    /// order; the same one adds any enemy not yet known at the end, so a defeat, which shrinks the list, keeps every
    /// ordinal. Ignored unless <see cref="ListOn"/>.</summary>
    public void Enemies(long package, IReadOnlyList<long> records) => Enemies(package, records, null);

    /// <summary>The enemy list as <see cref="Enemies(long, IReadOnlyList{long})"/> takes it, with each enemy's place on
    /// screen from the left (#1447), which <see cref="ScreenOrderOn"/> numbers by. A list's places are taken when it
    /// holds every enemy known and more than were placed, so a defeat keeps them.</summary>
    public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (!ListOn())
        {
            return;
        }
        lock (gate)
        {
            if (package != listPackage)
            {
                enemies.Clear();
                enemyHp.Clear();
                screenPlaces.Clear();
                battle++;
                listPackage = package;
            }
            foreach (var record in records.Where(record => !enemies.Contains(record)))
            {
                enemies.Add(record);
            }
            // Places from a list holding every enemy known: the first, or one that grew past the last placed (#1447). A
            // list a defeat shrank keeps the places it had.
            if (places is { } placed && placed.Count == records.Count && records.Count == enemies.Count &&
                records.Count > screenPlaces.Count)
            {
                screenPlaces.Clear();
                for (var i = 0; i < records.Count; i++)
                {
                    screenPlaces[records[i]] = placed[i];
                }
            }
            // The list belongs to this battle, so the quiet gap counts from it too.
            lastHit = Now();
        }
    }

    /// <summary>Hits said through <paramref name="announcer"/>, timed by <paramref name="time"/>; party members named
    /// by <paramref name="memberName"/> from their unit number, or null when unknown; <paramref name="cue"/> is played
    /// before each number, when there is one; <paramref name="outcomesOn"/> says whether to add ", knocked out",
    /// ", defeated" and ", revived" (<see cref="BattleFeature.BattleOutcomes"/>), on when null.</summary>
    public HitLines(
        IAnnouncer announcer,
        TimeProvider time,
        Func<int, string?> memberName,
        IHitCue? cue = null,
        Func<bool>? outcomesOn = null)
    {
        this.outcomesOn = outcomesOn ?? (() => true);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(memberName);
        this.announcer = announcer;
        this.time = time;
        this.memberName = memberName;
        this.cue = cue;
        repeats = new RepeatGate(RepeatMilliseconds, Now);
        // Read without the gate: the labels ask the names under it, so the names must never wait for it.
        enemyNames = new EnemyNames(() => Volatile.Read(ref battle));
        Actions = new ActionLines(announcer, Label)
        {
            On = () => ActionsOn(),
            EnemyName = hit => enemyNames.NameOf(hit.Target),
            Place = Place,
        };
    }

    private readonly EnemyNames enemyNames;

    /// <summary>The target cursor named the enemy at <paramref name="place"/> in <see cref="AllEnemies"/>'s order (#253,
    /// <see cref="TargetNames.Resolved"/>), so the action lines' exceptions name it so (#1449: "Spear weak").</summary>
    public void NameEnemyAt(int place, string name)
    {
        if (AllEnemies() is var all && place >= 0 && place < all.Count)
        {
            enemyNames.Learn(all[place].Target, name);
        }
    }

    /// <summary>Whether an action's hits are said as one line (#1449, <see cref="BattleFeature.BattleActionLines"/>),
    /// by <see cref="Actions"/>; off when unset.</summary>
    public Func<bool> ActionsOn { get; init; } = () => false;

    /// <summary>The action lines the hits go to while <see cref="ActionsOn"/>; told here of each new action and of the
    /// battle's end, and by the turn line, the member turn line and the end layout of the others.</summary>
    public ActionLines Actions { get; }

    public void Observe(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (!hit.HasNumber || !repeats.LetThrough(hit.Target, ((long)hit.HpChange << 32) | (uint)hit.HpLeft))
        {
            return;
        }
        string line;
        SpeechSet set;
        (int Index, int Count)? place;
        ActionHit grouped;
        lock (gate)
        {
            var now = Now();
            if (now - lastHit > BattleGapMilliseconds)
            {
                enemies.Clear();
                enemyHp.Clear();
                screenPlaces.Clear();
                battle++;
            }
            lastHit = now;
            if (hitsBattle != battle || hits is null)
            {
                // #1385: an action's hit lines are one set, so its lines don't replace each other while they wait; a
                // new action (ActionStarted) or battle starts the next set, which replaces this one's waiting lines.
                hits = new SpeechSet("hits");
                hitsBattle = battle;
            }
            set = hits;
            if (hit.Side == BattleSide.Enemy)
            {
                if (!enemies.Contains(hit.Target))
                {
                    enemies.Add(hit.Target);
                }
                enemyHp[hit.Target] = (hit.HpLeft, hit.HpMax);
            }
            if (hit.HpChange == 0)
            {
                return;
            }
            // The outcome the HP left shows (#254): 0 after damage is a knock-out or a defeat, a gain equal to the HP
            // left was a gain from 0, a revive. Read from the hit's own numbers; no banner is used.
            // It is its own setting while it is tested, so a normal install keeps the plain number.
            var outcome = (hit.HpLeft, hit.HpChange, hit.Side) switch
            {
                (0, < 0, BattleSide.Ally) => ", knocked out",
                (0, < 0, BattleSide.Enemy) => ", defeated",
                (_, > 0, BattleSide.Ally) when hit.HpLeft == hit.HpChange => ", revived",
                _ => "",
            };
            // The popup's style (#695), where the game's own popup marks a critical or a weakness.
            var style = !StyleOn() ? "" : hit.Style switch
            {
                BattleHit.CriticalStyle => ", critical",
                BattleHit.WeakStyle => ", weak",
                _ => "",
            };
            var said = outcomesOn() ? outcome : "";
            var change = Change(hit.HpChange) + style + said;
            // Numbers only (#855): the place goes to a sound, so an area attack's lines stay short.
            place = (PlaceSound ?? NumbersOnly)() ? hit.Side switch
            {
                BattleSide.Enemy => (OrderOf(hit.Target), enemies.Count),
                BattleSide.Ally when hit.Slot is { } at => (at, PartySlots),
                _ => null,
            } : null;
            line = NumbersOnly() ? change : hit.Side switch
            {
                BattleSide.Ally => hit.Slot is { } slot ? MemberSays(slot, hit.Unit, change) : $"Ally, {change}",
                BattleSide.Enemy => $"{EnemyLabel(hit.Target)}, {change}",
                _ => $"Target, {change}",
            };
            var order = hit.Side == BattleSide.Enemy ? OrderOf(hit.Target) : hit.Slot ?? PartySlots;
            grouped = new ActionHit(
                hit, order, Change(hit.HpChange), Word(style), Word(said), line, () => Cues(hit.Side, place));
        }
        // Outside the gate: the action lines take their own lock, and call back into Label under it.
        if (Actions.Add(grouped))
        {
            return;
        }
        Cues(hit.Side, place);
        announcer.Announce(new Announcement(line, Interrupt: false) { Kind = SpeechKind.BattleEvent, Set = set });
    }

    // ", weak" as the action line's exception word, "weak"; null for none.
    private static string? Word(string part) => part.Length == 0 ? null : part.TrimStart(',', ' ');

    private void Cues(BattleSide side, (int Index, int Count)? place)
    {
        if (place is var (index, count))
        {
            SlotCue?.Invoke(side, index, count);
        }
        cue?.Before(side);
    }

    /// <summary>A new action started (#1385): the hits that follow are a new set, so their lines replace the earlier
    /// actions' hit lines still waiting, and a long fight's lines don't pile up. Told by each move or item banner. With
    /// <see cref="ActionsOn"/>, the action before it is said as one line (#1449).</summary>
    public void ActionStarted()
    {
        lock (gate)
        {
            hits = null;
        }
        Actions.Next();
    }

    /// <summary>The enemies this battle has hit, in the order first hit (left to right with
    /// <see cref="ScreenOrderOn"/>): for the status and details keys.</summary>
    public IReadOnlyList<KnownEnemy> KnownEnemies()
    {
        lock (gate)
        {
            return [.. Ordered().Where(enemyHp.ContainsKey)
                .Select(enemy => new KnownEnemy(EnemyLabel(enemy), enemyHp[enemy].Hp, enemyHp[enemy].HpMax, enemy))];
        }
    }

    /// <summary>Every enemy this battle knows, hit or not, in its order (the list's with <see cref="ListOn"/>, left to
    /// right on screen with <see cref="ScreenOrderOn"/>), each with the HP its last hit left, null before one (#750).
    /// </summary>
    public IReadOnlyList<ListedEnemy> AllEnemies()
    {
        lock (gate)
        {
            return [.. Ordered().Select(enemy => enemyHp.TryGetValue(enemy, out var hp)
                ? new ListedEnemy(EnemyLabel(enemy), enemy, hp.Hp, hp.HpMax)
                : new ListedEnemy(EnemyLabel(enemy), enemy, null, null))];
        }
    }

    /// <summary>Where the enemy at target cursor <paramref name="slot"/> stands in <see cref="AllEnemies"/> (#1447):
    /// the slot is a list index (<see cref="BattleTargetSlot"/>), so with the screen order the two differ. Null when
    /// the slot is past the list.</summary>
    public int? PlaceAtSlot(int slot)
    {
        lock (gate)
        {
            return BattleTargetSlot.EnemyIndex(slot, enemies.Count) is { } index ? OrderOf(enemies[index]) : null;
        }
    }

    /// <summary>Whether enemies are numbered left to right on screen (#1447, <see cref="BattleFeature.BattleScreenOrder"/>)
    /// when the enemy list brought their places; the list order stands otherwise. Off when unset.</summary>
    public Func<bool> ScreenOrderOn { get; init; } = () => false;

    // Called under the gate: the enemies left to right with ScreenOrderOn and places read, any without one after them
    // in list order; else the list's own order.
    private List<long> Ordered() => screenPlaces.Count > 0 && ScreenOrderOn()
        ? [.. enemies.OrderBy(enemy => screenPlaces.TryGetValue(enemy, out var place) ? place : int.MaxValue)]
        : enemies;

    // Called under the gate: the enemy's zero-based number, -1 when unknown.
    private int OrderOf(long enemy) => Ordered().IndexOf(enemy);

    /// <summary>Whether this battle has hit an enemy it still remembers.</summary>
    public bool RemembersEnemies
    {
        get
        {
            lock (gate)
            {
                return enemies.Count > 0;
            }
        }
    }

    /// <summary>The battle is over (#750): its enemies are forgotten, so the next battle numbers its own from the
    /// first. The last action's line is said first, while its enemies are still named.</summary>
    public void BattleOver()
    {
        Actions.Ended();
        lock (gate)
        {
            enemies.Clear();
            enemyHp.Clear();
            screenPlaces.Clear();
            battle++;
        }
    }

    /// <summary>Which battle the known enemies belong to: a number that changes each time a battle's enemies are
    /// forgotten, so a key that remembers an enemy (#767) can tell a record address reused by the next battle.
    /// </summary>
    public long Battle
    {
        get
        {
            lock (gate)
            {
                return battle;
            }
        }
    }

    /// <summary>An HP change as said: damage as its number ("34"), a gain as "34 healed".</summary>
    private static string Change(long change) => change < 0
        ? string.Create(CultureInfo.InvariantCulture, $"{-change}")
        : string.Create(CultureInfo.InvariantCulture, $"{change} healed");

    /// <summary>A party member's name followed by <paramref name="rest"/> (a number): <c>memberName</c>'s, or "First
    /// ally," and so on by slot. The comma and the ordinal word keep the reader from running the slot into the number
    /// ("Ally 1 141" sounds like 1141).</summary>
    public string MemberSays(int slot, int? unit, string rest) =>
        unit is { } known && memberName(known) is { Length: > 0 } name
            ? $"{name} {rest}"
            : $"{Ordinal(slot + 1, "ally")}, {rest}";

    /// <summary>The hit's target as the hit lines name it, for another line about it (#164): an enemy by its ordinal
    /// ("Second enemy"; "Enemy" when not yet numbered), a party member by name or slot ("First ally").</summary>
    public string Label(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        lock (gate)
        {
            return hit.Side switch
            {
                BattleSide.Enemy => enemies.Contains(hit.Target) ? EnemyLabel(hit.Target) : "Enemy",
                BattleSide.Ally when hit.Slot is { } slot =>
                    hit.Unit is { } unit && memberName(unit) is { Length: > 0 } name ? name : Ordinal(slot + 1, "ally"),
                BattleSide.Ally => "Ally",
                _ => "Target",
            };
        }
    }

    /// <summary>"First ally", "Second enemy", ... ; past the tenth, "11th ally".</summary>
    internal static string Ordinal(int n, string noun) => $"{OrdinalWord(n)} {noun}";

    /// <summary>"First", "Second", ... ; past the tenth, "11th".</summary>
    internal static string OrdinalWord(int n) => n >= 1 && n <= Ordinals.Length
        ? Ordinals[n - 1]
        : string.Create(CultureInfo.InvariantCulture, $"{n}th");

    private static readonly string[] Ordinals =
        ["First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth"];

    /// <summary>The hit's target by its place alone, never its name ("Second enemy", "Enemy"), for the action lines'
    /// bars (#1555: one scheme by position, no names); a party member as <see cref="Label"/> names it.</summary>
    public string Place(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        lock (gate)
        {
            return hit.Side == BattleSide.Enemy && enemies.Contains(hit.Target) ? PlaceLabel(hit.Target) : Label(hit);
        }
    }

    // Called under the gate. The cursor's name when it gave one (2026-12-04c: "Feral Hundo, 1 of 1" at the start, then
    // "Enemy, 39 of 80" from the HP key).
    private string EnemyLabel(long enemy) => enemyNames.NameOf(enemy) ?? PlaceLabel(enemy);

    // Called under the gate.
    private string PlaceLabel(long enemy) =>
        enemies.Count > 1
            ? Ordinal(OrderOf(enemy) + 1, "enemy")
            : "Enemy";

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();
}
