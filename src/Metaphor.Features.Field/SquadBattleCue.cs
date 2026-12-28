using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>A cue when a field enemy comes close enough for the game's engage (Y on the pad) to start a Squad Battle
/// (#1583), stunned or not (the maintainer, 2026-12-04). The game's own engage test isn't found; the reach is a setting
/// (<see cref="ReachSlider"/>) whose default is the mod's: on game build 548ddc95… (Steam build 18330018) the 11 engage
/// presses first logged each started a battle, at 103 to 415 units, and one of the later presses that near did not
/// (docs/findings/field-squad-battle-engage-logged.md); the real edge is [NEEDS VERIFICATION]. The cue also plays in the
/// opening, where the maintainer says no battle can be started: what unlocks the engage isn't found
/// (docs/findings/field-squad-battle-unlock-not-found.md), so nothing gates it. Whether the engage needs
/// the enemy in front, as the strike does, is [NEEDS VERIFICATION] too; the cue doesn't ask.
/// <para>Any live enemy counts: its HP above 0, or unread. The cue plays once, from the nearest enemy in reach, when the
/// first comes into reach, and again only after every one has left it by <see cref="LeaveSlack"/> more, as
/// <see cref="StrikeReach"/> does. The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the
/// field only in free roam, at most once per <see cref="CheckIntervalMilliseconds"/>.</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.SquadBattleCue)]
public sealed class SquadBattleCue : IInputControls
{
    /// <summary>The least time between two reads of the field: ten a second, as the strike cue.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How much farther than the reach an enemy goes before it has left reach.</summary>
    public const double LeaveSlack = 60;

    /// <summary>How far above or below an enemy is still in reach, as the strike cue: [NEEDS VERIFICATION].</summary>
    public const double HeightReach = Nearby.HeightThreshold;

    /// <summary>The settings file's <c>limits.field.squadBattleReach</c>, in game units: how near, on the ground, an
    /// enemy is in engage reach. 400 by default, a guess inside every logged engage (see the class).</summary>
    public static SliderLimit ReachSlider { get; } = new("field", "squadBattleReach", 400, 100, 1000, 50)
    {
        Spoken = "Squad Battle reach",
        Description = "How near, in game units (100 is a step), a field enemy must be for the Squad Battle cue " +
            "(`squadBattleCue`). The game's own distance isn't known yet; 400 is inside every engage logged so far.",
        Order = 103,
    };

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Func<double> reach;
    private readonly Func<bool> headShadow;
    private readonly NavSamples samples;

    /// <summary>Where the cue's designed sound comes from; <see cref="NavSamples.None"/> when none were given.</summary>
    public NavSamples Samples => samples;
    private readonly FreeRoamGate roam;
    private long checkedAt;
    private bool checkedOnce;
    private bool inReach;

    /// <summary>A Squad Battle cue that reads <paramref name="field"/>, plays on <paramref name="cues"/>, keeps time by
    /// <paramref name="milliseconds"/> and acts only while <paramref name="on"/> says so, within
    /// <paramref name="reach"/> game units (<see cref="ReachSlider"/>'s default when null). Its far ear is shaded while
    /// <paramref name="headShadow"/> says so (#1035); with a designed sound in <paramref name="samples"/> it plays that
    /// instead of its notes.</summary>
    public SquadBattleCue(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Func<double>? reach = null,
        Func<bool>? headShadow = null, NavSamples? samples = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.reach = reach ?? (() => ReachSlider.Default);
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
                var nearest = Nearest(view, reach() + (was ? LeaveSlack : 0));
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
        cues.Play(Cue.SquadBattleInReach, pan, headShadow(), samples.For(Cue.SquadBattleInReach));
    }

    // The nearest live enemy within the reach, or null.
    private static FieldUnit? Nearest(FieldView view, double within)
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
            var (distance, _, _) = Nearby.Measure(pose, unit, view.DoorReachValue);
            if (distance < within && Math.Abs(unit.Y - pose.Y) < HeightReach && distance < best)
            {
                nearest = unit;
                best = distance;
            }
        }
        return nearest;
    }
}
