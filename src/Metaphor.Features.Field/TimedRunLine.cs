using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Says what the timed run on map 146 is as each try starts (#2042). The game runs the character along the
/// route at a dash, movement only turns them up to 20 degrees off it, and breaking an obstacle slows them
/// (docs/findings/timed-run-map-146-static.md, game build 548ddc95…, Steam build 18330018). The obstacles get no cue
/// (#2042's criterion 3): with no input the run broke six and still finished on Easy, about 0.2 s ahead of the floor.
/// Which way a push goes on screen is <c>[NEEDS VERIFICATION]</c>, and a wrong cue is worse than none. The line is
/// urgent, so it cuts the game's report lines, which speak through the run.
/// <para>The line waits for free roam, for at most <see cref="WaitMilliseconds"/>: the run's flags are the game's own
/// word that it is on, and whether the idle scene reads as free roam through it is <c>[NEEDS VERIFICATION]</c>.</para>
/// </summary>
[FeatureSetting<FieldFeature>(FieldFeature.TimedRun)]
public sealed class TimedRunLine : IInputControls
{
    /// <summary>How long a started run's line waits for free roam before it is said anyway.</summary>
    public const long WaitMilliseconds = 1000;

    private readonly Func<bool?> running;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate gate;
    private readonly Func<string?> steering;
    private readonly Func<long> milliseconds;
    private readonly Lock locked = new();
    private bool on;
    private long? startedAt;

    /// <param name="running">Whether the run is on (<see cref="TimedRun.Running"/>); null, unread, changes nothing.</param>
    /// <param name="announcer">Where the line is said, behind its setting.</param>
    /// <param name="gate">The free-roam gate (rule 19), over reads the run itself doesn't end.</param>
    /// <param name="steering">The player's own movement control to the sides, or null when it can't be read.</param>
    /// <param name="milliseconds">The clock.</param>
    public TimedRunLine(
        Func<bool?> running, IAnnouncer announcer, FreeRoamGate gate, Func<string?> steering, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(steering);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.running = running;
        this.announcer = announcer;
        this.gate = gate;
        this.steering = steering;
        this.milliseconds = milliseconds;
    }

    /// <summary>Hands the pad's buttons on untouched.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Says the line when a try has started, then hands the keys on untouched.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    /// <summary>The line, naming <paramref name="control"/> when it is known.</summary>
    public static string Text(string? control) =>
        "Timed run, about 17 seconds. You run on your own, and obstacles slow you down. " +
        (control is null ? "Steering only moves you sideways." : $"Steering with {control} only moves you sideways.");

    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private void Check()
    {
        string text;
        lock (locked)
        {
            try
            {
                if (running() is not { } now)
                {
                    return;
                }
                if (!now)
                {
                    on = false;
                    startedAt = null;
                    return;
                }
                if (!on)
                {
                    on = true;
                    startedAt = milliseconds();
                }
                if (startedAt is not { } started || (!gate.Open() && milliseconds() - started < WaitMilliseconds))
                {
                    return;
                }
                text = Text(steering());
                startedAt = null;
            }
            catch (Exception)
            {
                return;
            }
        }
        // Urgent, not a notice: the game's own report lines speak through the whole run, so a queued line went stale
        // unsaid in the one run logged (2026-12-17).
        announcer.Announce(new Announcement(text, Interrupt: false) { Kind = SpeechKind.Urgent });
    }
}
