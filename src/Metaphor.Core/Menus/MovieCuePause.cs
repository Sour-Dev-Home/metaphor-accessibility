using System.Globalization;
using Metaphor.Core.Input;

namespace Metaphor.Core.Menus;

/// <summary>What the movie hooks call on <see cref="MovieCuePause"/>: a port the recording decorates (#1872).
/// </summary>
public interface IMovieCuePause
{
    /// <inheritdoc cref="MovieCuePause.Wanted"/>
    bool Wanted { get; }

    /// <inheritdoc cref="MovieCuePause.Frame"/>
    MovieCueAction Frame(int id, double seconds);

    /// <inheritdoc cref="MovieCuePause.Played"/>
    void Played(int id);
}

/// <summary>What the hook does to the movie after one frame of <see cref="MovieCuePause.Frame"/>.</summary>
public enum MovieCueAction
{
    /// <summary>Nothing: the movie plays or stays as it is.</summary>
    None,

    /// <summary>Pause the movie through the movie manager's own pause, with 1.</summary>
    Pause,

    /// <summary>Resume the movie the mod paused, through the same pause with 0.</summary>
    Resume,
}

/// <summary>Pauses a movie at its described moments (#1018, #822's design: pause at a cue, read the description,
/// resume): the movie's playing step hands each frame's movie id and time here, on the game's thread, and the hook makes
/// the pause call this asks for (docs/findings/movie-cue-pause-static.md, game build 548ddc95, Steam 18330018). The cues
/// are movie times in seconds, armed by the feature that knows the movie about to play; each fires once, in order, one
/// per pause. A minor cue (#2489) never pauses the movie by itself: once passed it waits for <see cref="AskMinor"/>,
/// until a later one passes or the movie stops. They belong to the movie whose play came last
/// within <see cref="PlayBeforeArmMilliseconds"/> before arming, else to the next one played (#2160: the play comes about
/// 10 ms before the movie's file compiles, and other movies step beside it, docs/findings/movie-start-order-and-focus-pause-session.md); with no play ever heard, to the
/// first movie seen stepping. A held movie resumes on <see cref="Continue"/>, after the hold limit, or as the setting
/// turns off; the game's own resume of it (its window getting the focus back) is undone on the next frame, with the
/// limit counted afresh. While it holds, the game gets no pad buttons, no keys and no mouse button presses
/// (<see cref="IInputBlock"/>): a press on a paused movie answers the game's unseen Skip? question and skipped it in the
/// 2026-12-17 session, and a left click resumed one in the 2026-12-18 session. Once the key
/// has asked to continue, input is blocked for <see cref="ContinueGraceMilliseconds"/> more, for the movie's next frame to
/// resume it, then no longer (#2172); the hold itself ends on the movie's next frame. A hold whose
/// movie stops calling its step (skipped, say) lapses at the hold limit, once another movie's frame or a new arming
/// comes, so it never blocks later cues, the keys or the details key for longer. No cue fires while the game holds the
/// movie paused itself (the Skip? menu, the window in the background). That the time is seconds of movie time is our
/// reading, [NEEDS VERIFICATION]. Thread-safe: frames come from the game's thread, the player's key from the input
/// thread.</summary>
public sealed class MovieCuePause : IMoviePauseCallObserver, IMovieCuePause, IInputBlock
{
    /// <summary>How long before an arming a movie's play still counts as that movie's (#2160): the play came 10 ms
    /// before its file's compile both times in the 2026-12-17 session.</summary>
    public const long PlayBeforeArmMilliseconds = 2000;

    /// <summary>How long input stays blocked after <see cref="Continue"/> while the movie hasn't resumed (#2172): its
    /// next frame resumes it at once, so a movie silent for this long has stopped stepping, and the player's presses
    /// reach the game again instead of being swallowed up to the hold limit.</summary>
    public const long ContinueGraceMilliseconds = 500;

    /// <summary>How long after a cue pauses the movie by itself <see cref="JustPaused"/> lasts (#2489): a press meant
    /// for the playing movie lands this late at most, and nobody lets a description go on this soon.</summary>
    public const long JustPausedMilliseconds = 500;

    private readonly Func<bool> on;
    private readonly Func<long> now;
    private readonly long holdLimitMilliseconds;
    private readonly Lock gate = new();
    private IReadOnlyList<double> cues = [];
    private Action<int>? reached;
    private string scene = "";
    private bool armed;
    private int? movie;
    private int next;
    private int? held;
    private long heldSince;
    private long? ownPauseAt;
    private bool continueAsked;
    private long continueAskedAt;
    private bool pauseAgain;
    private int? gamePaused;
    private int? lastPlay;
    private long lastPlayAt;
    private Func<int, bool> isMinor = _ => false;
    private int? minorPassed;
    private long? minorAskedAt;
    private long movieFrameAt;

    /// <param name="on">Whether the feature's setting is on; read each frame, so it can change while the game runs.
    /// </param>
    /// <param name="now">The clock for the hold limit, in milliseconds.</param>
    /// <param name="holdLimitMilliseconds">How long a held movie waits for the player before it resumes by itself.
    /// </param>
    public MovieCuePause(Func<bool> on, Func<long> now, long holdLimitMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(now);
        this.on = on;
        this.now = now;
        this.holdLimitMilliseconds = holdLimitMilliseconds;
    }

    /// <summary>Where each movie start, binding, hold, resume and game pause is noted (#2160): the report log. None
    /// when omitted. Ids, scene file names and times only, never a description.</summary>
    public Action<string>? Note { get; init; }

    /// <summary>The float a function returns in <c>xmm0</c>, from the <c>double</c> a pointer-sized declaration (rule 9)
    /// reads there: its low 32 bits. The movie manager's time by id returns its seconds so.</summary>
    public static double FloatInLowHalf(double xmm0) =>
        BitConverter.Int32BitsToSingle((int)BitConverter.DoubleToInt64Bits(xmm0));

    /// <summary>Whether the hook has anything to do this frame: cues armed with the setting on, or a movie still held.
    /// The hook reads no memory and calls nothing while this is false.</summary>
    public bool Wanted
    {
        get
        {
            lock (gate)
            {
                return held is not null || (armed && on());
            }
        }
    }

    /// <summary>Whether the mod holds a movie paused at a cue now.</summary>
    public bool Holding
    {
        get
        {
            lock (gate)
            {
                return IsHolding();
            }
        }
    }

    /// <summary>Whether the cue pauses are on now: the setting, read afresh. A movie with cues then has no card said
    /// before it (#2160, the maintainer's decision of 2026-12-18).</summary>
    public bool IsOn => on();

    /// <summary>The game gets no pad buttons while a movie is held (#2160).</summary>
    public bool BlocksPad => Holding;

    /// <summary>The game gets no keys while a movie is held (#2160).</summary>
    public bool BlocksKeys => Holding;

    /// <summary>The game gets no mouse button presses while a movie is held (#2160): a left click resumed a held movie
    /// through the game's own step in the 2026-12-18 session (docs/findings/movie-hold-mouse-click-session.md).
    /// </summary>
    public bool BlocksMouse => Holding;

    /// <summary>Whether a cue has only just paused the movie by itself (#2489). The details key asks a playing movie for
    /// its minor cue and lets a held one go on, so a press meant for the first that lands just after such a pause must
    /// not cut the description that started. Never for a pause the player asked for.</summary>
    public bool JustPaused
    {
        get
        {
            lock (gate)
            {
                return IsHolding() && ownPauseAt is { } at && now() - at < JustPausedMilliseconds;
            }
        }
    }

    /// <summary>Whether <see cref="AskMinor"/> has a cue to read now (#2489): a minor cue passed since the last stop, in
    /// a movie that is playing. A movie that ended or was skipped sends no more frames, so after
    /// <see cref="ContinueGraceMilliseconds"/> without one it has none, and the key does its usual work.</summary>
    public bool MinorReady
    {
        get
        {
            lock (gate)
            {
                return IsMinorReady();
            }
        }
    }

    private bool IsMinorReady() =>
        minorPassed is not null && held is null && gamePaused != movie && on() &&
        now() - movieFrameAt < ContinueGraceMilliseconds;

    // Whether input is blocked: a movie is held, not past its limit, and either not yet continued or continued within the
    // grace period (called under the gate).
    private bool IsHolding() =>
        held is not null && !Lapsed() && (!continueAsked || now() - continueAskedAt < ContinueGraceMilliseconds);

    // Whether the hold has reached its limit; a movie still calling its step is resumed then, so a hold past it belongs
    // to a movie that stopped (called under the gate).
    private bool Lapsed() => now() - heldSince >= holdLimitMilliseconds;

    // A new arming or disarming means a new movie file: a lapsed hold and the game's pause of an old movie end (under the
    // gate).
    private void NewMovie()
    {
        movie = null;
        minorPassed = null;
        minorAskedAt = null;
        gamePaused = null;
        if (held is not null && Lapsed())
        {
            Release();
        }
    }

    private void Release()
    {
        held = null;
        continueAsked = false;
        pauseAgain = false;
    }

    private static string Seconds(double seconds) => seconds.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The movie manager played <paramref name="id"/>: the cues armed and not yet bound belong to it, and an
    /// arming soon after binds to it.</summary>
    public void Played(int id)
    {
        string? bound = null;
        lock (gate)
        {
            lastPlay = id;
            lastPlayAt = now();
            if (armed && movie is null)
            {
                movie = id;
                bound = scene;
            }
        }
        Note?.Invoke($"movie: play id={id}");
        if (bound is not null)
        {
            Note?.Invoke($"movie: cues of {bound} on id={id}");
        }
    }

    /// <summary>Arms the next movie's cues, in seconds from its start, ascending; <paramref name="onReached"/> is told
    /// each cue's index as its pause is asked for, to say its description. Replaces any earlier cues; a movie already
    /// held stays held until it resumes or its hold lapses.</summary>
    /// <param name="cueSeconds">The cue times.</param>
    /// <param name="onReached">Says a cue reached.</param>
    /// <param name="sceneName">The movie's scene, for the report log only.</param>
    /// <param name="minor">Whether the cue at an index is minor (#2489), so said only when the player asks; none is
    /// when omitted.</param>
    public void Arm(
        IReadOnlyList<double> cueSeconds, Action<int> onReached, string sceneName = "", Func<int, bool>? minor = null)
    {
        ArgumentNullException.ThrowIfNull(cueSeconds);
        ArgumentNullException.ThrowIfNull(onReached);
        ArgumentNullException.ThrowIfNull(sceneName);
        for (var i = 0; i < cueSeconds.Count; i++)
        {
            if (!double.IsFinite(cueSeconds[i]) || (i > 0 && cueSeconds[i] < cueSeconds[i - 1]))
            {
                throw new ArgumentException("cue times must be finite and ascending", nameof(cueSeconds));
            }
        }
        int? bound;
        lock (gate)
        {
            cues = [.. cueSeconds];
            reached = onReached;
            isMinor = minor ?? (_ => false);
            scene = sceneName;
            armed = cues.Count > 0;
            next = 0;
            NewMovie();
            if (armed && lastPlay is { } played && now() - lastPlayAt <= PlayBeforeArmMilliseconds)
            {
                movie = played;
            }
            bound = armed ? movie : null;
        }
        Note?.Invoke(
            $"movie: {cueSeconds.Count} cues of {sceneName} armed, " + (bound is { } id ? $"on id={id}" : "for the next play"));
    }

    /// <summary>Drops the armed cues: the next movie has none. A movie already held stays held until it resumes or its hold
    /// lapses.
    /// </summary>
    public void Disarm()
    {
        lock (gate)
        {
            armed = false;
            cues = [];
            reached = null;
            NewMovie();
        }
    }

    /// <summary>The player asks the held movie to go on; it resumes on its next frame. False when nothing is held, so
    /// the key can do its usual work.</summary>
    public bool Continue()
    {
        lock (gate)
        {
            if (!IsHolding())
            {
                return false;
            }
            if (!continueAsked)
            {
                continueAsked = true;
                continueAskedAt = now();
            }
            return true;
        }
    }

    /// <summary>The player asks for the latest minor cue passed (#2489): the movie pauses on its next frame and the cue
    /// is said, held like any other. False when there is none (<see cref="MinorReady"/>), so the key can do its usual
    /// work. An ask no frame answers within <see cref="ContinueGraceMilliseconds"/> is dropped, so it never pauses the
    /// movie long after the press; such a press, just after a movie's end, says nothing.</summary>
    public bool AskMinor()
    {
        lock (gate)
        {
            if (!IsMinorReady())
            {
                return false;
            }
            minorAskedAt = now();
            return true;
        }
    }

    /// <summary>One frame of the playing movie <paramref name="id"/>, at <paramref name="seconds"/> into it.</summary>
    public MovieCueAction Frame(int id, double seconds)
    {
        var (action, say, index, line) = Step(id, seconds);
        if (line is not null)
        {
            Note?.Invoke(line);
        }
        say?.Invoke(index);
        return action;
    }

    private (MovieCueAction Action, Action<int>? Say, int Index, string? Line) Step(int id, double seconds)
    {
        lock (gate)
        {
            if (held is { } heldId && heldId != id)
            {
                // Another movie plays: the held one stays held until its limit, then its hold lapses.
                if (!Lapsed())
                {
                    return (MovieCueAction.None, null, 0, null);
                }
                Release();
            }
            if (held is not null)
            {
                var why = continueAsked ? "key" : !on() ? "setting off" : Lapsed() ? "limit" : null;
                if (why is null)
                {
                    if (!pauseAgain)
                    {
                        return (MovieCueAction.None, null, 0, null);
                    }
                    pauseAgain = false;
                    return (MovieCueAction.Pause, null, 0, $"movie: held again id={id} at {Seconds(seconds)} s");
                }
                // A movie the game resumed and nobody held again is playing already.
                var playing = pauseAgain;
                Release();
                return playing
                    ? (MovieCueAction.None, null, 0, null)
                    : (MovieCueAction.Resume, null, 0, $"movie: resume id={id} at {Seconds(seconds)} s ({why})");
            }
            if (!armed || !on())
            {
                return (MovieCueAction.None, null, 0, null);
            }
            if (movie is null && lastPlay is null)
            {
                movie = id;
            }
            if (movie != id || gamePaused == id)
            {
                return (MovieCueAction.None, null, 0, null);
            }
            movieFrameAt = now();
            if (Due(seconds) is not { } index)
            {
                return (MovieCueAction.None, null, 0, null);
            }
            held = id;
            heldSince = now();
            ownPauseAt = isMinor(index) ? null : heldSince;
            continueAsked = false;
            pauseAgain = false;
            minorPassed = null;
            return (MovieCueAction.Pause, reached, index,
                $"movie: hold id={id} {scene} cue {index} of {cues.Count} at {Seconds(seconds)} s, due {Seconds(cues[index])} s");
        }
    }

    // The cue to pause at now, or null: the minor one the player asked for, before any cue due on this same frame, else
    // the next that isn't minor. Minor ones passed on the way wait for the key (called under the gate).
    private int? Due(double seconds)
    {
        var asked = minorAskedAt is { } at && now() - at < ContinueGraceMilliseconds;
        minorAskedAt = null;
        if (asked && minorPassed is { } minor)
        {
            return minor;
        }
        while (next < cues.Count && seconds >= cues[next])
        {
            var index = next++;
            if (!isMinor(index))
            {
                return index;
            }
            minorPassed = index;
        }
        return null;
    }

    /// <summary>Every call of the movie manager's pause, the mod's own included: a pause the mod didn't ask for holds
    /// back the cues until the game resumes the movie; the game's resume of the held movie (no press reaches the game
    /// while it is held, so its window getting the focus back, or a click) is undone on the next frame, with the hold's
    /// limit counted afresh.</summary>
    public void Paused(int id, bool paused)
    {
        string? line = null;
        lock (gate)
        {
            if (paused)
            {
                if (held != id)
                {
                    gamePaused = id;
                    line = movie == id ? $"movie: game paused id={id}" : null;
                }
            }
            else
            {
                if (gamePaused == id)
                {
                    gamePaused = null;
                    line = movie == id ? $"movie: game resumed id={id}" : null;
                }
                if (held == id && continueAsked)
                {
                    // The player asked to go on anyway: the game's resume does it.
                    Release();
                }
                else if (held == id)
                {
                    pauseAgain = true;
                    heldSince = now();
                    line = $"movie: game resumed held id={id}";
                }
            }
        }
        if (line is not null)
        {
            Note?.Invoke(line);
        }
    }
}
