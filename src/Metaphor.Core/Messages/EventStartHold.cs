using System.Globalization;

namespace Metaphor.Core.Messages;

/// <summary>The event-hold probe (#1424): an in-engine scene's timeline moves only when the game calls its per-frame
/// step, so skipping that step before the scene's first <c>Msg_</c> command holds the first line and its voice
/// (docs/findings/event-first-box-hold-static.md; never tried in the game, <c>[NEEDS VERIFICATION]</c>). This decides,
/// for each step, whether to skip it: a scene's <c>message/event/&lt;scene&gt;.msg</c> compiling arms the hold, the
/// first step after that of a timeline at frame 0 or before starts it on that timeline, and it ends on the timeout, the scene's end (the next scene's
/// compile) or the Skip? menu. One hold per scene; other timelines are never held. Each line it logs is ids and numbers,
/// no game text. Thread-safe: compiles, steps and the Skip? menu may come from different game threads.</summary>
public sealed class EventStartHold
{
    /// <summary>The hold when the opt-in file names none: long enough to hear by ear, short enough not to look hung.
    /// </summary>
    public const int DefaultSeconds = 5;

    /// <summary>The longest hold the opt-in file may ask for.</summary>
    public const int MaxSeconds = 60;

    /// <summary>How long an arm waits for a step before it lapses, so a scene that never steps a timeline doesn't leave
    /// the hold armed for a later, unrelated one (a battle's, say).</summary>
    public const long ArmMilliseconds = 20_000;

    // Timelines whose first step was logged; cleared when full, so a long session doesn't grow it.
    private const int SeenLimit = 256;

    private readonly long holdMilliseconds;
    private readonly Func<long> now;
    private readonly Action<string> log;
    private readonly Lock gate = new();
    private readonly HashSet<long> seen = [];

    private (string Scene, long Since)? armed;
    private (string Scene, long Timeline, long Since)? held;

    /// <summary>A hold of <paramref name="holdMilliseconds"/>, timed by <paramref name="now"/> in milliseconds, whose
    /// lines go to <paramref name="log"/>.</summary>
    public EventStartHold(long holdMilliseconds, Func<long> now, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(log);
        this.holdMilliseconds = holdMilliseconds;
        this.now = now;
        this.log = log;
    }

    /// <summary>The hold in seconds the opt-in file's <paramref name="text"/> asks for: a whole number from 1 to
    /// <see cref="MaxSeconds"/>, else <see cref="DefaultSeconds"/>.</summary>
    public static int Seconds(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
        value is > 0 and <= MaxSeconds
            ? value
            : DefaultSeconds;

    /// <summary>The scene a compiled message file belongs to, its file name, when <paramref name="path"/> is an
    /// in-engine scene's <c>message/event/&lt;scene&gt;.msg</c> (as <c>CompileMsgFile</c> logs
    /// <c>EN/message/event/e01_004_001.msg</c>, event-start-and-voice-end-signals.md); else null.</summary>
    public static string? SceneOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var normal = path.Replace('\\', '/');
        var slash = normal.LastIndexOf('/');
        if (slash < 0 || !normal[..(slash + 1)].EndsWith("message/event/", StringComparison.OrdinalIgnoreCase) ||
            !normal.EndsWith(".msg", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var scene = normal[(slash + 1)..^4];
        return scene.Length == 0 ? null : scene;
    }

    /// <summary>A message file compiled at <paramref name="path"/>: an event scene's arms the hold, and ends one still
    /// running for the scene before.</summary>
    public void Compiled(string path)
    {
        if (SceneOf(path) is not { } scene)
        {
            return;
        }
        lock (gate)
        {
            if (held is not null)
            {
                Release("scene-end");
            }
            armed = (scene, now());
            log($"event arm scene={scene}");
        }
    }

    /// <summary>The Skip? menu was asked for: a hold running ends, so the skip isn't kept waiting.</summary>
    public void SkipMenu() => End("skip");

    /// <summary>The hook couldn't hold the step it was told to: a hold running ends, so the log doesn't claim one.
    /// </summary>
    public void Failed() => End("write-failed");

    private void End(string reason)
    {
        lock (gate)
        {
            if (held is not null)
            {
                Release(reason);
            }
        }
    }

    /// <summary>One step of <paramref name="timeline"/>, whose frame is <paramref name="frame"/>: true when the hook
    /// skips it (the hold starts or goes on), false when the game's step runs.</summary>
    public bool Step(long timeline, int frame)
    {
        lock (gate)
        {
            if (seen.Count >= SeenLimit)
            {
                seen.Clear();
            }
            if (seen.Add(timeline))
            {
                log(string.Create(CultureInfo.InvariantCulture, $"event step timeline=0x{timeline:x} frame={frame}"));
            }
            if (held is { } hold)
            {
                if (now() - hold.Since >= holdMilliseconds)
                {
                    Release("timeout");
                    return false;
                }
                return timeline == hold.Timeline;
            }
            if (armed is not { } arm)
            {
                return false;
            }
            if (now() - arm.Since > ArmMilliseconds)
            {
                armed = null;
                log($"event arm dropped scene={arm.Scene} reason=no-step");
                return false;
            }
            // Only a timeline at its start: one already running (the scene's, compiled late, or another's) keeps going.
            if (frame > 0)
            {
                return false;
            }
            armed = null;
            held = (arm.Scene, timeline, now());
            log(string.Create(CultureInfo.InvariantCulture,
                $"event hold-start scene={arm.Scene} timeline=0x{timeline:x} frame={frame}"));
            return true;
        }
    }

    // Under the gate.
    private void Release(string reason)
    {
        var hold = held!.Value;
        held = null;
        log(string.Create(CultureInfo.InvariantCulture,
            $"event hold-release scene={hold.Scene} reason={reason} after={now() - hold.Since}ms"));
    }
}
