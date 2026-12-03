using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Says a field strike's result (#696, the maintainer's Q32 of 2026-11-22): "Hit" when a field enemy's HP drops,
/// "Defeated" when it reaches 0. The HP is <see cref="FieldUnit.Hp"/>, which the game's field-damage handler
/// (<c>fldEnemy::vf58</c>) lowers and <c>FldEnemyIsDead</c> tests against 0 on game build 548ddc95… (Steam build
/// 18330018); high confidence in code, but that a strike of the player's is what lowers it, and that a defeated enemy
/// is still read at 0, are [NEEDS VERIFICATION] (docs/findings/field-enemy-strikes-and-notice-static.md). It isn't only
/// the player's: on 2026-11-29 a scripted escape lowered it three times with no attack pressed (#1154), so a drop is
/// said only within <see cref="AttackWindowMilliseconds"/> of the player's field attack, which the field controls hand
/// on from each pad read and mouse press (<see cref="Pad"/>, <see cref="Mouse"/>). Each attack makes one read's drops a
/// strike; a drop within <see cref="ChainWindowMilliseconds"/> after it that no new attack accounts for, on any enemy, is
/// a chain hit (the maintainer's decision of 2026-11-30: an enemy that explodes when struck hurts the ones around it).
/// While the pad's attack is held, each read marks it again. Only the
/// enemies the nearby list reads, within its radius, are seen. "Stunned" is <see cref="StunCallouts"/>'s, the strike's
/// reach <see cref="StrikeReach"/>'s (#186), "Battle!" the battle start's (<c>BattleBeginsLine</c>), and the Result
/// box's numbers <see cref="Result"/>'s.
/// <para>The field controls call <see cref="Check"/> on every keyboard read. It reads the field only in free roam and at
/// most once per <see cref="CheckIntervalMilliseconds"/>. An enemy is followed from read to read as the nearest one
/// within <see cref="SameEnemyDistance"/> of where it was, and let go once unseen for <see cref="LeaveMilliseconds"/>.
/// In a Debug build each drop is logged with the player's distance and bearing to the enemy, the strike's reach for
/// #186's tick, and an enemy let go soon after a hit is logged too: a defeat the HP didn't show, or a command battle.
/// </para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.FieldStrikes)]
public sealed class FieldStrikes
{
    /// <summary>What a drop that leaves HP is said as.</summary>
    public const string HitText = "Hit";

    /// <summary>What a drop to 0 is said as.</summary>
    public const string DefeatedText = "Defeated";

    /// <summary>The least time between two reads of the field: ten a second, so a defeated enemy is read before it
    /// goes.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How long a followed enemy goes unseen before it is let go.</summary>
    public const long LeaveMilliseconds = 1000;

    /// <summary>Ground distance within which an enemy is the one already followed: more than a chasing enemy covers
    /// between two reads at running speed (about 700 units a second, <see cref="Beacon.ArrivalDistance"/>).</summary>
    public const double SameEnemyDistance = 200;

    /// <summary>What a drop soon after a strike that no new attack accounts for is said as (#1154): the maintainer's
    /// chain hit, an enemy hurt by the explosion of one the player struck.</summary>
    public const string ChainHitText = "Chain hit";

    /// <summary>What such a drop to 0 is said as.</summary>
    public const string ChainDefeatedText = "Chain hit, defeated";

    /// <summary>The field attack on the pad (#1154): X, <c>0x8000</c> in the game's pad mask on game build 548ddc95…
    /// (Steam build 18330018), the default binding. By ear on 2026-11-30 an Xbox pad's X attacked and logged as
    /// <c>buttons=0x8000</c> 242 ms before the strike (#1154's capture), the mask the Key Configuration stores
    /// (docs/findings/key-config-bindings-and-capture-static.md). The current binding is in the game's live action map
    /// (docs/findings/live-action-bindings-static.md), but the attack's input action there isn't pinned yet (#1229), so
    /// a remapped attack isn't followed. Should become a setting after the settings reorganisation (#1174).
    /// </summary>
    public const int PadAttackButton = 0x8000;

    /// <summary>The field attack on the mouse (#1154): right click, by ear on 2026-11-30 on game build 548ddc95…
    /// (#1154's capture; the keyboard read listed nothing for it). That it is the default binding, not this player's,
    /// is [NEEDS VERIFICATION]; a remapped attack isn't followed, nor one bound to a key. Should become a setting after
    /// #1174.</summary>
    public const MouseButton MouseAttackButton = MouseButton.Right;

    /// <summary>How long after the attack button was last down an HP drop is still the player's strike (#1154): 1.5 s.
    /// It covers the swing reaching the enemy plus a <see cref="CheckIntervalMilliseconds"/> read (242 ms from press to
    /// strike on 2026-11-30), while a drop the game scripts without a strike (2026-11-29: three in 330 ms, 17 s after
    /// the notice, no attack pressed) falls outside it. Should become a setting after #1174 if a check asks for one.
    /// </summary>
    public const long AttackWindowMilliseconds = 1500;

    /// <summary>How long after a strike a drop no new attack accounts for is a chain hit (#1154): 2 s. In #1154's
    /// capture of 2026-11-30 the exploding enemy's drops came 766 to 1425 ms after the strike, on game build 548ddc95…;
    /// whether an explosion's damage can come later is [NEEDS VERIFICATION].</summary>
    public const long ChainWindowMilliseconds = 2000;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly FreeRoamGate roam;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Action<string>? log;
    private readonly List<Followed> followed = [];
    private long checkedAt;
    private bool checkedOnce;
    private long? attackAt;
    private bool attackUnused;
    private long? struckAt;

    /// <summary>Callouts that read <paramref name="field"/>, speak through <paramref name="announcer"/>, keep time by
    /// <paramref name="milliseconds"/> and write each drop, as numbers, to <paramref name="log"/> when there is one
    /// (Debug builds).</summary>
    public FieldStrikes(IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        roam = new FreeRoamGate(field);
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.log = log;
    }

    /// <summary>Takes one made pad read's <paramref name="buttons"/>: <see cref="PadAttackButton"/> down marks the
    /// player's attack now.</summary>
    public void Pad(int buttons)
    {
        if ((buttons & PadAttackButton) != 0)
        {
            Attacked();
        }
    }

    /// <summary>Takes one press of a mouse <paramref name="button"/>: <see cref="MouseAttackButton"/> marks the player's
    /// attack now.</summary>
    public void Mouse(MouseButton button)
    {
        if (button == MouseAttackButton)
        {
            Attacked();
        }
    }

    private void Attacked()
    {
        lock (gate)
        {
            attackAt = milliseconds();
            attackUnused = true;
        }
    }

    /// <summary>Reads the field when a check is due and the player roams freely, and says the strongest result since the
    /// last read: "Defeated" over "Hit", over "Chain hit, defeated", over "Chain hit". A read that throws says nothing, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public void Check()
    {
        string? text;
        string? reward = null;
        lock (gate)
        {
            var now = milliseconds();
            if (checkedOnce && now - checkedAt < CheckIntervalMilliseconds)
            {
                return;
            }
            checkedOnce = true;
            checkedAt = now;
            var zero = false;
            var open = false;
            try
            {
                open = roam.Open();
                text = open && field.Read() is { } view ? Landed(view, now, out zero) : null;
            }
            catch (Exception)
            {
                return;
            }
            try
            {
                reward = Rewarded(open, now, zero);
            }
            catch (Exception)
            {
                // A failed purse or EXP read drops only the result, never the strike's line.
                reward = null;
            }
        }
        if (text is not null)
        {
            announcer.Announce(new Announcement(text, Interrupt: false));
        }
        if (reward is not null)
        {
            Result?.Announcer.Announce(new Announcement(reward, Interrupt: false));
        }
    }

    /// <summary>The field Result box's numbers (#696), told of each read and whether an enemy's HP reached 0 in it,
    /// whoever's the drop; none when the purse can't be read.</summary>
    public FieldResult? Result { get; init; }

    // Out of free roam the result's baseline goes stale (a battle, a shop), so it is dropped until roam reopens.
    private string? Rewarded(bool open, long now, bool zero)
    {
        if (!open)
        {
            Result?.Closed();
            return null;
        }
        return Result?.Step(now, zero);
    }

    private string? Landed(FieldView view, long now, out bool zero)
    {
        zero = false;
        var hit = false;
        var defeated = false;
        var chainHit = false;
        var chainDefeated = false;
        // A strike needs an attack it hasn't used yet; a drop soon after one with none is a chain hit.
        var attacked = attackUnused && attackAt is { } pressed && now - pressed <= AttackWindowMilliseconds;
        var chained = !attacked && struckAt is { } struck && now - struck <= ChainWindowMilliseconds;
        var claimed = new HashSet<Followed>();
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy || unit.Hp is not { } hp)
            {
                continue;
            }
            var match = followed.Where(enemy => !claimed.Contains(enemy) && enemy.Within(unit))
                .MinBy(enemy => enemy.Distance(unit));
            if (match is null)
            {
                match = new Followed();
                followed.Add(match);
            }
            else if (hp < match.Hp)
            {
                defeated |= attacked && hp <= 0;
                hit |= attacked && hp > 0;
                chainDefeated |= chained && hp <= 0;
                chainHit |= chained && hp > 0;
                zero |= hp <= 0;
                match.HitAt = now;
                Log(view, unit, match.Hp, hp, now, attacked ? "strike" : chained ? "chain" : "none");
            }
            claimed.Add(match);
            match.At(unit, hp, now);
        }
        if (hit || defeated)
        {
            attackUnused = false;
            struckAt = now;
        }
        foreach (var gone in followed.Where(enemy => now - enemy.SeenAt >= LeaveMilliseconds))
        {
            if (gone.HitAt is { } at && gone.SeenAt - at < LeaveMilliseconds)
            {
                log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"strike lost lastHp={gone.Hp} hitBeforeGone={now - at}ms"));
            }
        }
        followed.RemoveAll(enemy => now - enemy.SeenAt >= LeaveMilliseconds);
        return defeated ? DefeatedText
            : hit ? HitText
            : chainDefeated ? ChainDefeatedText
            : chainHit ? ChainHitText
            : null;
    }

    private void Log(FieldView view, FieldUnit unit, int before, int after, long now, string said)
    {
        if (log is null)
        {
            return;
        }
        var (distance, bearing, _) = Nearby.Measure(view.Pose, unit, view.DoorReachValue);
        var attackAgo = attackAt is { } at
            ? string.Create(CultureInfo.InvariantCulture, $"{now - at}ms")
            : "none";
        log(string.Create(CultureInfo.InvariantCulture,
            $"strike hp={before}->{after} distance={distance:0.#} bearing={bearing:0.###} heightDiff={unit.Y - view.Y:0.#} stunned={unit.Stunned} at=({unit.X:0.#},{unit.Z:0.#}) player=({view.X:0.#},{view.Z:0.#}) attackAgo={attackAgo} said={said}"));
    }

    private sealed class Followed
    {
        private float x;
        private float z;

        public int Hp { get; private set; }

        public long SeenAt { get; private set; }

        public long? HitAt { get; set; }

        public double Distance(FieldUnit unit)
        {
            var dx = unit.X - x;
            var dz = unit.Z - z;
            return Math.Sqrt((dx * dx) + (dz * dz));
        }

        public bool Within(FieldUnit unit) => Distance(unit) < SameEnemyDistance;

        public void At(FieldUnit unit, int hp, long now) => (x, z, Hp, SeenAt) = (unit.X, unit.Z, hp, now);
    }
}
