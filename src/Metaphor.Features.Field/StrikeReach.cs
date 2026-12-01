using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field;

/// <summary>A cue when a field enemy comes within the strike's reach in front of the player (#186), so a blind player
/// knows a field attack now lands the first strike. The reach is the mod's, from the strikes logged on 2026-11-30 and
/// 2026-12-01 on game build 548ddc95… (Steam build 18330018): the strikes that landed were read at most 401.9 units
/// away and, past 200 units, at most 0.375 rad off the character's facing (two closer ones on stunned enemies were
/// wider), and the one press logged out of reach, at about 680 units, missed
/// (docs/findings/field-strike-reach-logged.md). The game's own reach test isn't found, so the real edge, and that
/// every enemy inside this reach can be struck, are [NEEDS VERIFICATION].
/// <para>Any live enemy counts: its HP above 0, or unread. Whether it has noticed the player doesn't matter, since
/// <see cref="EnemyAwareness"/> says the notice, not the reach, and the logged hits landed on enemies chasing the
/// player. The cue plays once, from the nearest enemy in reach, when the first comes into reach, and again only after
/// every one has left it by <see cref="LeaveSlack"/> and <see cref="LeaveFacingSlack"/> more, so an enemy on the edge
/// doesn't flutter it.</para>
/// <para>The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the field only in free roam,
/// at most once per <see cref="CheckIntervalMilliseconds"/>.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.StrikeReach)]
public sealed class StrikeReach : IInputControls
{
    /// <summary>The least time between two reads of the field: ten a second, so the cue comes before a running player
    /// is past the enemy.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How near, on the ground, an enemy is in reach: the farthest logged strike read 401.9 units away.
    /// </summary>
    public const double ReachDistance = 400;

    /// <summary>How far either side of the character's facing an enemy is in reach, in radians (about 23°): the widest
    /// logged strike past 200 units was 0.375.</summary>
    public const double FacingReach = 0.4;

    /// <summary>How far above or below an enemy is still in reach: <see cref="Nearby.HeightThreshold"/>, past which
    /// the game offers nothing to interact with either. [NEEDS VERIFICATION]: every logged strike was level.</summary>
    public const double HeightReach = Nearby.HeightThreshold;

    /// <summary>How much farther than <see cref="ReachDistance"/> an enemy goes before it has left reach.</summary>
    public const double LeaveSlack = 60;

    /// <summary>How much wider than <see cref="FacingReach"/> an enemy turns before it has left reach (about 9°).
    /// </summary>
    public const double LeaveFacingSlack = 0.15;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Func<bool> headShadow;
    private readonly NavSamples samples;

    /// <summary>Where the cue's designed sound comes from (#1085); <see cref="NavSamples.None"/> when none were given.
    /// </summary>
    public NavSamples Samples => samples;
    private readonly FreeRoamGate roam;
    private long checkedAt;
    private bool checkedOnce;
    private bool inReach;

    /// <summary>A strike-in-reach cue that reads <paramref name="field"/>, plays on <paramref name="cues"/>, keeps time
    /// by <paramref name="milliseconds"/> and acts only while <paramref name="on"/> says so. Its far ear is shaded
    /// while <paramref name="headShadow"/> says so (#1035), off when null; with a designed sound in
    /// <paramref name="samples"/> (#1085) it plays that instead of its notes.</summary>
    public StrikeReach(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Func<bool>? headShadow = null,
        NavSamples? samples = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.headShadow = headShadow ?? (() => false);
        this.samples = samples ?? NavSamples.None;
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

    /// <summary>Reads the field when a check is due, the feature is on and the player roams freely, and plays the cue
    /// when an enemy has come into reach since the last read. Off or out of free roam, nothing is in reach, so an
    /// enemy already there when it comes back is cued. A read that throws does nothing, so it never reaches the game.
    /// </summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it does nothing.")]
    public void Check()
    {
        double pan;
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
                    inReach = false;
                    return;
                }
                var was = inReach;
                var nearest = Nearest(view, was ? LeaveSlack : 0, was ? LeaveFacingSlack : 0);
                inReach = nearest is not null;
                if (was || nearest is null)
                {
                    return;
                }
                pan = CameraFrame.Pan(CameraFrame.Bearing(view.Pose, nearest.X, nearest.Z));
            }
            catch (Exception)
            {
                return;
            }
        }
        cues.Play(Cue.StrikeInReach, pan, headShadow(), samples.For(Cue.StrikeInReach));
    }

    // The nearest live enemy within the reach, widened by the slacks, or null.
    private static FieldUnit? Nearest(FieldView view, double slack, double facingSlack)
    {
        var pose = view.Pose;
        FieldUnit? nearest = null;
        var best = double.MaxValue;
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy || unit.Hp is <= 0)
            {
                continue;
            }
            var (distance, bearing, _) = Nearby.Measure(pose, unit, view.DoorReachValue);
            if (distance < ReachDistance + slack && Math.Abs(bearing) < FacingReach + facingSlack &&
                Math.Abs(unit.Y - pose.Y) < HeightReach && distance < best)
            {
                nearest = unit;
                best = distance;
            }
        }
        return nearest;
    }
}
