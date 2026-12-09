using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a condition a hit gives or ends (#164, #1273): the conditions the hit's row gives
/// (<see cref="BattleHit.Inflicted"/>) and takes off (<see cref="BattleHit.Removed"/>), and the unit's condition word
/// against the one last seen for it, from its last hit or the battle's enemy list. A bit <see cref="Name"/> names is
/// said by the game's own word ("Second enemy, Poison", "Poison ends, on Second enemy", <see cref="ConditionNames"/>),
/// any other by its number ("Enemy, new condition 3"). The first sight of a unit's word only sets what was seen;
/// <see cref="SaidElsewhere"/> says nothing. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the unit record's <c>+0x1c</c> is a condition mask
/// (docs/findings/enemy-stun-break-and-battle-condition-static.md), and the hit's row holds the conditions it gives at
/// <c>+0x8</c> and takes off at <c>+0xC</c> before its popup is made
/// (docs/findings/battle-hit-row-inflicted-and-removed-conditions-static.md). The game writes the row into the unit's
/// word only after the popup, so the word read on a hit is the one before it; a given condition can push out one of
/// its group (docs/findings/battle-unit-condition-word-written-after-the-popup-static.md). Where one wears off on its
/// own wasn't found: that is heard on the unit's next hit, <c>[NEEDS VERIFICATION]</c> by ear. Every unit is forgotten
/// when a new battle's list comes.
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleConditions)]
public sealed class NewConditions : IBattleHitObserver, IBattleEnemyObserver
{
    /// <summary>The bits said by other lines: the start stun's <see cref="BattleStartStun.StunBit"/> and the
    /// knock-out bit <c>0x80000</c> (the hit lines' outcome).</summary>
    public const int SaidElsewhere = BattleStartStun.StunBit | KnockedOut;

    private const int KnockedOut = 0x80000;
    // The bits 0x1000 to 0x40000: a given one clears the others.
    private const int SecondGroup = 0x7f000;

    private readonly IBattleUnits units;
    private readonly IAnnouncer announcer;
    private readonly Func<BattleHit, string> label;
    private readonly Lock gate = new();
    // Each unit's conditions as expected after its last hit (the word read then, with that hit's row applied), and the
    // bits where that expectation isn't yet borne out by a read word; this battle's units only.
    private readonly Dictionary<long, (int Bits, int Unconfirmed)> seen = [];
    private long package;
    private long lines;

    /// <summary>Conditions read through <paramref name="units"/>, said through <paramref name="announcer"/>, each unit
    /// named by <paramref name="label"/> (the hit lines' <see cref="HitLines.Label"/>).</summary>
    public NewConditions(IBattleUnits units, IAnnouncer announcer, Func<BattleHit, string> label)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(label);
        this.units = units;
        this.announcer = announcer;
        this.label = label;
    }

    /// <summary>A condition mask with a single bit's name ("Poison"), or null to say its number; none given names
    /// nothing.</summary>
    public Func<int, string?> Name { get; init; } = _ => null;

    /// <summary>Told each change it sees, for dev mode's log; null logs nothing.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>The battle's enemy list: a new package forgets the last battle's enemies, and each enemy not yet seen
    /// has its conditions now as its first sight, so a condition its first hit gives is said.</summary>
    public void Enemies(long package, IReadOnlyList<long> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        lock (gate)
        {
            if (package != this.package)
            {
                // Party members too (#1273's reviewer): a member's conditions may change between battles unseen, and
                // one gone by the next battle isn't an ending to say then. What a first hit gives is its row's.
                seen.Clear();
                this.package = package;
            }
            foreach (var record in records.Where(record => !seen.ContainsKey(record)))
            {
                if (units.Conditions(record) is { } bits)
                {
                    seen[record] = (bits, 0);
                }
            }
        }
    }

    public void Observe(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (hit.Side == BattleSide.Unknown)
        {
            return;
        }
        int fresh;
        int ended;
        lock (gate)
        {
            // Read under the gate, so two hits on one unit can't store an older word after a newer one.
            var now = units.Conditions(hit.Target);
            var known = seen.TryGetValue(hit.Target, out var last);
            var was = last.Bits;
            // The unit's word against what was expected of it: a bit set since is new, a bit gone has ended (worn off,
            // or taken off by a hit not heard). A bit an earlier row gave or took off that no read word has borne out
            // yet is left alone: whether the game writes it before or after the popup is unknown, and it may never.
            var set = known && now is { } setNow ? setNow & ~was & ~last.Unconfirmed : 0;
            // A knock-out's reset (0x3e82f0) clears the rest of the word, which the knock-out line covers: what a unit
            // expected knocked out has lost isn't said ending.
            var gone = known && now is { } goneNow && (was & KnockedOut) == 0
                ? was & ~goneNow & ~last.Unconfirmed
                : 0;
            // The row as the game applies it after the popup: what it takes off, then what it gives, unless the unit
            // is still knocked out. A given condition can push out one of its group, which ends on this hit.
            // The word read may not yet hold an earlier hit of the same action, so a knock-out expected since counts.
            var cleared = (now ?? was) & ~hit.Removed;
            var down = ((cleared | (known ? was & ~hit.Removed : 0)) & KnockedOut) != 0;
            var given = down ? 0 : hit.Inflicted;
            var expected = Give(cleared, given);
            // Only one the unit was expected to have: an earlier hit's push-out the word doesn't show yet isn't again.
            var pushedOut = cleared & ~expected & (known ? was : ~0);
            // A row's bit the unit was already expected to have (another hit of the same poisoning) isn't new again,
            // nor one it wasn't expected to have ending. What a knock-out clears, the knock-out line covers.
            fresh = ((given & ~(known ? was : 0)) | set) & ~SaidElsewhere;
            var knockedOut = (expected & KnockedOut) != 0;
            ended = ((hit.Removed & (known ? was : ~0)) | gone | (knockedOut ? 0 : pushedOut))
                & ~SaidElsewhere & ~fresh;
            var unconfirmed = last.Unconfirmed | given | hit.Removed | pushedOut;
            seen[hit.Target] = (expected, now is { } read ? unconfirmed & (expected ^ read) : unconfirmed);
            if (fresh == 0 && ended == 0 && (now is null || now == was))
            {
                return;
            }
            Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"target=0x{hit.Target:x} side={hit.Side} was=0x{was:x} now=0x{now ?? 0:x} inflicted=0x{hit.Inflicted:x} removed=0x{hit.Removed:x} new=0x{fresh:x} ended=0x{ended:x}"));
        }
        string? name = null;
        for (var bits = (uint)fresh; bits != 0; bits &= bits - 1)
        {
            var bit = BitOperations.TrailingZeroCount(bits);
            var condition = Name(1 << bit) ?? string.Create(CultureInfo.InvariantCulture, $"new condition {bit}");
            if (InAction(hit, condition))
            {
                continue;
            }
            name ??= label(hit);
            Say($"{name}, {condition}");
        }
        for (var bits = (uint)ended; bits != 0; bits &= bits - 1)
        {
            var bit = BitOperations.TrailingZeroCount(bits);
            var condition = Name(1 << bit) ?? string.Create(CultureInfo.InvariantCulture, $"condition {bit}");
            // With action lines on it goes into the action's line after the target ("Second enemy Poison ends"), so
            // it isn't heard before the hit that ended it.
            if (InAction(hit, $"{condition} ends"))
            {
                continue;
            }
            name ??= label(hit);
            // #1273 (after Arcana 0.9.0's idea, credit only): which condition ended, and on whom.
            Say($"{condition} ends, on {name}");
        }
    }

    // A unit's word after it is given conditions, as 0x3e8810 writes it (build 548ddc95…,
    // docs/findings/battle-unit-condition-word-written-after-the-popup-static.md): a non-zero low byte replaces the
    // unit's low byte; a knock-out, else any bit of the second group, replaces that group; other bits stay.
    private static int Give(int word, int given)
    {
        if ((given & 0xff) != 0)
        {
            word = (word & ~0xff) | (given & 0xff);
        }
        var group = (given & KnockedOut) != 0 ? KnockedOut : given & SecondGroup;
        return group == 0 ? word : (word & ~SecondGroup) | group;
    }

    // A battle event (#1459's reviewer: with no kind the policy passed it on ahead of the action lines), never dropped
    // (#1449: a condition is a danger line), in a set of its own so no later line takes its place.
    private void Say(string text) =>
        announcer.Announce(new Announcement(text, Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Lasting = true,
            Set = new SpeechSet(
                string.Create(CultureInfo.InvariantCulture, $"condition {Interlocked.Increment(ref lines)}")),
        });

    /// <summary>Takes a new condition into its action's line (#1449, <see cref="ActionLines.Note"/>: "Basilio
    /// Anxiety", never dropped) and returns true, or returns false for a line of its own. By default false.</summary>
    public Func<BattleHit, string, bool> InAction { get; init; } = (_, _) => false;
}
