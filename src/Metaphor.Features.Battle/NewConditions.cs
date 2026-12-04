using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a condition newly set on a hit unit (#164): as a hit lands, the unit's condition word against the one
/// last seen for it, from its last hit or the battle's enemy list. A bit <see cref="Name"/> names is said by the game's
/// own word ("Second enemy, Poison", <see cref="ConditionNames"/>), any other by its number ("Enemy, new condition 3").
/// The first sight of a unit only sets what was seen; a cleared bit and <see cref="SaidElsewhere"/> say nothing. Safe to
/// call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the unit record's <c>+0x1c</c> is a condition mask
/// (docs/findings/enemy-stun-break-and-battle-condition-static.md), and a hit's new bit is already in it when the hit's
/// popup is made (docs/findings/battle-condition-bits-on-hits-logged.md). A party member's record outlives a battle, so
/// it is remembered across them; the first hit on a member this game session only sets what was seen. A condition set
/// after the popup is heard on the unit's next hit.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleConditions)]
public sealed class NewConditions : IBattleHitObserver, IBattleEnemyObserver
{
    /// <summary>The bits said by other lines: the start stun's <see cref="BattleStartStun.StunBit"/> and the
    /// knock-out bit <c>0x80000</c> (the hit lines' outcome).</summary>
    public const int SaidElsewhere = BattleStartStun.StunBit | 0x80000;

    private readonly IBattleUnits units;
    private readonly IAnnouncer announcer;
    private readonly Func<BattleHit, string> label;
    private readonly Lock gate = new();
    // Each unit's conditions when last seen, and whether it is a party member, kept across battles.
    private readonly Dictionary<long, (int Bits, bool Member)> seen = [];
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

    /// <summary>Told each change it sees, for a Debug build's log; null logs nothing.</summary>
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
                foreach (var enemy in seen.Where(entry => !entry.Value.Member).Select(entry => entry.Key).ToList())
                {
                    seen.Remove(enemy);
                }
                this.package = package;
            }
            foreach (var record in records.Where(record => !seen.ContainsKey(record)))
            {
                if (units.Conditions(record) is { } bits)
                {
                    seen[record] = (bits, false);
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
        lock (gate)
        {
            // Read under the gate, so two hits on one unit can't store an older word after a newer one.
            if (units.Conditions(hit.Target) is not { } now)
            {
                return;
            }
            var known = seen.TryGetValue(hit.Target, out var last);
            var was = last.Bits;
            seen[hit.Target] = (now, hit.Side == BattleSide.Ally);
            if (!known || now == was)
            {
                return;
            }
            Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"target=0x{hit.Target:x} side={hit.Side} was=0x{was:x} now=0x{now:x} new=0x{now & ~was:x}"));
            fresh = now & ~was & ~SaidElsewhere;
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
            // A battle event (#1459's reviewer: with no kind the policy passed it on ahead of the action lines), never
            // dropped (#1449: a new condition is a danger line), in a set of its own so no later line takes its place.
            announcer.Announce(new Announcement($"{name}, {condition}", Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                Lasting = true,
                Set = new SpeechSet(
                    string.Create(CultureInfo.InvariantCulture, $"condition {Interlocked.Increment(ref lines)}")),
            });
        }
    }

    /// <summary>Takes a new condition into its action's line (#1449, <see cref="ActionLines.Note"/>: "Basilio
    /// Anxiety", never dropped) and returns true, or returns false for a line of its own. By default false.</summary>
    public Func<BattleHit, string, bool> InAction { get; init; } = (_, _) => false;
}
