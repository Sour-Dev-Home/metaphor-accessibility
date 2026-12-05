using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field;

/// <summary>A sound and a line when a field enemy notices the player, and a softer sound when it gives up (#649, the
/// maintainer's design of 2026-11-22: "a distinct alert sound from the enemy's direction plus '&lt;enemy&gt; noticed
/// you' once; when it gives up, a softer falling sound, no speech"). It reads each nearby enemy's AI state,
/// <see cref="FieldUnit.AiState"/>, which only Debug builds read, so it is heard only in by-ear sessions until a
/// session settles the states.
/// <para>An enemy notices when its state, or the state it is asked to change to, is one of <see cref="NoticedStates"/>
/// (silently for <see cref="AttackStates"/>, which the game sounds itself),
/// pinned from the Debug session logs on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-enemy-chase-states.md); and it gives up when it enters one of <see cref="LostStates"/>, or is
/// back in the state it was in before it noticed, its patrol, whatever that index is ([NEEDS VERIFICATION]). Debug
/// builds log each enemy's
/// every state change.</para>
/// <para>The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the field only in free roam,
/// at most once per <see cref="CheckIntervalMilliseconds"/>. Enemies carry no id, so one is followed by where it
/// stands: the enemy nearest where a followed one was, within <see cref="SameEnemyDistance"/>, is that one, and one
/// unseen for <see cref="ForgetMilliseconds"/> is forgotten.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.EnemyAwareness)]
public sealed class EnemyAwareness : IInputControls
{
    /// <summary>The least time between two reads of the field: five a second.</summary>
    public const long CheckIntervalMilliseconds = 200;

    /// <summary>The state <c>FldEnemySetAIState_Discover</c> requests (<c>0x1e</c>); taken as "noticed you".
    /// [NEEDS VERIFICATION]</summary>
    public const int NoticedState = 30;

    /// <summary>The states that mean an enemy has noticed the player, current or requested, on game build 548ddc95…
    /// (Steam build 18330018): 5 and 6, which a chase can start in straight from a calm state (by ear 2026-12-01c;
    /// the names <c>Attack</c> and <c>AttackWait</c> are [NEEDS VERIFICATION]); <see cref="NoticedState"/>; and 31,
    /// the perception test's choice (docs/findings/field-enemy-chase-states.md).</summary>
    public static IReadOnlySet<int> NoticedStates { get; } = new HashSet<int> { 5, 6, NoticedState, 31 };

    /// <summary>States 5 and 6 of <see cref="NoticedStates"/>, an attack: they start a chase, so its end still plays the
    /// give-up cue, but the game plays its own attack sound, so they play and say nothing (by ear 2026-12-05).</summary>
    public static IReadOnlySet<int> AttackStates { get; } = new HashSet<int> { 5, 6 };

    /// <summary>States 3 and 4, which carry a chase on but also occur far from the player, so they are neither a notice
    /// nor a calm state to give up into (docs/findings/field-enemy-chase-states.md).</summary>
    public static IReadOnlySet<int> ChaseStates { get; } = new HashSet<int> { 3, 4 };

    /// <summary>States 14 and 15, which end a chase as surely as the calm state does: in every Debug log on game build
    /// 548ddc95… 14 follows only 3, 4 or 6 and leads only into 38, and 15 follows only 38 and leads into a calm state
    /// or a fresh attack (by ear 2026-12-01d). The names <c>Lost</c> and <c>LostWarn</c> are [NEEDS VERIFICATION]
    /// (docs/findings/field-enemy-chase-states.md).</summary>
    public static IReadOnlySet<int> LostStates { get; } = new HashSet<int> { 14, 15 };

    /// <summary>States 38 and 23, which the logs show going back into a chase (<c>38-&gt;4</c> 18 times, every exit
    /// from 23 into 4, 5 or 6), so they neither end a chase nor are a calm state to give up into
    /// (docs/findings/field-enemy-chase-states.md).</summary>
    public static IReadOnlySet<int> MidChaseStates { get; } = new HashSet<int> { 38, 23 };

    /// <summary>How far an enemy may move between two reads and still be the one followed: a chase is quick.</summary>
    public const double SameEnemyDistance = 300;

    /// <summary>How long a followed enemy goes unseen before it is forgotten.</summary>
    public const long ForgetMilliseconds = 5000;

    /// <summary>What is said when an enemy notices the player. The mod reads no enemy names, so it says "Enemy".
    /// </summary>
    public const string NoticedText = "Enemy noticed you";

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Action<string>? log;
    private readonly Func<bool> headShadow;
    private readonly NavSamples samples;

    /// <summary>Where the cues' designed sounds come from (#1085); <see cref="NavSamples.None"/> when none were given.
    /// </summary>
    public NavSamples Samples => samples;
    private readonly FreeRoamGate roam;
    private readonly List<Followed> followed = [];
    private long checkedAt;
    private bool checkedOnce;
    private int numbered;

    // A chase runs from the first notice until every followed enemy has given up; the voice says it once per chase.
    private bool chasing;
    private bool newChase;

    /// <summary>Awareness cues that read <paramref name="field"/>, play on <paramref name="cues"/>, speak through
    /// <paramref name="announcer"/>, keep time by <paramref name="milliseconds"/>, act only while <paramref name="on"/>
    /// says so, and write each enemy's state changes to <paramref name="log"/> when there is one (Debug builds). Each
    /// cue's far ear is shaded while <paramref name="headShadow"/> says so (<see cref="FieldFeature.HeadShadow"/>,
    /// #1035), read on each cue; off when null. A cue with a designed sound in <paramref name="samples"/> (#1085)
    /// plays that sound instead of its notes.</summary>
    public EnemyAwareness(
        IFieldReads field, ICuePlayer cues, IAnnouncer announcer, Func<long> milliseconds, Func<bool> on,
        Action<string>? log = null, Func<bool>? headShadow = null, NavSamples? samples = null)
    {
        this.headShadow = headShadow ?? (() => false);
        this.samples = samples ?? NavSamples.None;
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.on = on;
        this.log = log;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Hands the pad's buttons on untouched.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Checks the enemies, then hands the keys on untouched.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    /// <summary>Reads the field when a check is due, the feature is on and the player roams freely, and plays a cue for
    /// each enemy that noticed the player or gave up since the last read. A read that throws does nothing, so it never
    /// reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it does nothing.")]
    public void Check()
    {
        List<(Cue Cue, double Pan)> heard;
        bool speak;
        lock (gate)
        {
            var now = milliseconds();
            if (checkedOnce && now - checkedAt < CheckIntervalMilliseconds)
            {
                return;
            }
            checkedOnce = true;
            checkedAt = now;
            try
            {
                if (!on() || !roam.Open() || field.Read() is not { } view)
                {
                    return;
                }
                heard = Follow(view, now);
                speak = newChase;
            }
            catch (Exception)
            {
                return;
            }
        }
        var shaded = heard.Count > 0 && headShadow();
        foreach (var (cue, pan) in heard)
        {
            cues.Play(cue, pan, shaded, samples.For(cue));
        }
        if (speak)
        {
            announcer.Announce(new Announcement(NoticedText, Interrupt: false) { Kind = SpeechKind.Urgent });
        }
    }

    // Matches this read's enemies to the followed ones and returns the cues their changes call for. Called under the
    // gate.
    private List<(Cue Cue, double Pan)> Follow(FieldView view, long now)
    {
        var heard = new List<(Cue Cue, double Pan)>();
        newChase = false;
        chasing = followed.Any(f => f.Noticed && now - f.SeenAt < ForgetMilliseconds);
        var pose = view.Pose;
        var taken = new HashSet<Followed>();
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy || unit.AiState is null)
            {
                continue;
            }
            var one = followed
                .Where(f => !taken.Contains(f) && f.Distance(unit) < SameEnemyDistance)
                .MinBy(f => f.Distance(unit));
            if (one is null)
            {
                one = new Followed(++numbered);
                followed.Add(one);
            }
            taken.Add(one);
            var dx = unit.X - pose.X;
            var dz = unit.Z - pose.Z;
            var pan = CameraFrame.Pan(CameraFrame.Bearing(pose, unit.X, unit.Z));
            if (one.Changed(unit))
            {
                log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"enemy ai n={one.Number} state={Text(one.State)}->{Text(unit.AiState)} ") +
                    string.Create(CultureInfo.InvariantCulture,
                        $"requested={Text(unit.AiRequested)} calm={Text(one.Calm)} noticed={(one.Noticed ? 1 : 0)} ") +
                    string.Create(CultureInfo.InvariantCulture,
                        $"at=({unit.X:0.#},{unit.Z:0.#}) distance={Math.Sqrt((dx * dx) + (dz * dz)):0.#}"));
            }
            if (one.See(unit, now) is { } cue)
            {
                heard.Add((cue, pan));
                if (cue == Cue.EnemyNoticed && !chasing)
                {
                    chasing = true;
                    newChase = true;
                }
            }
        }
        followed.RemoveAll(f => now - f.SeenAt >= ForgetMilliseconds);
        chasing = followed.Any(f => f.Noticed);
        return heard;
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "-";

    // One enemy followed from read to read: where it was, its last states, the state it was in before it noticed (its
    // calm one) and whether it has noticed the player.
    private sealed class Followed(int number)
    {
        private float x;
        private float z;
        private bool seen;

        public int Number => number;

        public long SeenAt { get; private set; }

        public int? State { get; private set; }

        public int? Requested { get; private set; }

        public int? Calm { get; private set; }

        public bool Noticed { get; private set; }

        public double Distance(FieldUnit unit)
        {
            var dx = unit.X - x;
            var dz = unit.Z - z;
            return Math.Sqrt((dx * dx) + (dz * dz));
        }

        public bool Changed(FieldUnit unit) => !seen || unit.AiState != State || unit.AiRequested != Requested;

        // Takes this read of it and returns the cue its change calls for, if any.
        public Cue? See(FieldUnit unit, long now)
        {
            (x, z, SeenAt, State, Requested, seen) = (unit.X, unit.Z, now, unit.AiState, unit.AiRequested, true);
            var alert = (State is { } state && NoticedStates.Contains(state)) ||
                (Requested is { } requested && NoticedStates.Contains(requested));
            if (!Noticed && alert)
            {
                Noticed = true;
                // An attack starts the chase silently: the game plays its own sound (by ear 2026-12-05).
                return Discovery(State) || Discovery(Requested) ? Cue.EnemyNoticed : null;
            }
            var lost = State is { } current && LostStates.Contains(current);
            var calmAgain = Calm is { } calm && State == calm && (Requested is null || Requested == calm);
            if (Noticed && !alert && (lost || calmAgain))
            {
                Noticed = false;
                return Cue.EnemyGaveUp;
            }
            // 3 and 4 carry a chase on, and 38 and 23 occur mid-chase, so an enemy first read in one hasn't shown its
            // calm state yet; nor has one read in a lost state.
            if (!Noticed && !alert && !(State is { } moving &&
                (ChaseStates.Contains(moving) || MidChaseStates.Contains(moving) || LostStates.Contains(moving))))
            {
                Calm = State;
            }
            return null;
        }

        private static bool Discovery(int? state) =>
            state is { } s && NoticedStates.Contains(s) && !AttackStates.Contains(s);
    }
}
