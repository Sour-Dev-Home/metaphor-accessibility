namespace Metaphor.Core.Menus;

/// <summary>What the movie step hook calls on <see cref="MovieCuePause"/>: a port the recording decorates (#1872).
/// </summary>
public interface IMovieCuePause
{
    /// <inheritdoc cref="MovieCuePause.Wanted"/>
    bool Wanted { get; }

    /// <inheritdoc cref="MovieCuePause.Frame"/>
    MovieCueAction Frame(int id, double seconds);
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
/// are movie times in seconds, armed by the feature that knows the movie about to play; they belong to the first movie
/// id seen after arming, each fires once, in order, one per pause. A held movie resumes on <see cref="Continue"/>, on
/// the game's own resume (heard through every pause call; by our reading the playing step resumes a paused movie on a
/// confirm press, [NEEDS VERIFICATION] by ear), after the hold limit, or as the setting turns off. A hold whose movie
/// stops calling its step (skipped, say) lapses at the hold limit, once another movie's frame or a new arming comes, so
/// it never blocks later cues or the details key for longer. No cue fires while the game holds the movie paused itself
/// (the Skip? menu). That the time is seconds of movie time is our reading, [NEEDS VERIFICATION]. Thread-safe: frames
/// come from the game's thread, the player's key from the input thread.</summary>
public sealed class MovieCuePause : IMoviePauseCallObserver, IMovieCuePause
{
    private readonly Func<bool> on;
    private readonly Func<long> now;
    private readonly long holdLimitMilliseconds;
    private readonly Lock gate = new();
    private IReadOnlyList<double> cues = [];
    private Action<int>? reached;
    private bool armed;
    private int? movie;
    private int next;
    private int? held;
    private long heldSince;
    private bool continueAsked;
    private int? gamePaused;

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
                return held is not null && !Lapsed();
            }
        }
    }

    // Whether the hold has reached its limit; a movie still calling its step is resumed then, so a hold past it belongs
    // to a movie that stopped (called under the gate).
    private bool Lapsed() => now() - heldSince >= holdLimitMilliseconds;

    // A new arming or disarming means a new movie file: a lapsed hold and the game's pause of an old movie end (under the
    // gate).
    private void NewMovie()
    {
        movie = null;
        gamePaused = null;
        if (held is not null && Lapsed())
        {
            held = null;
            continueAsked = false;
        }
    }

    /// <summary>Arms the next movie's cues, in seconds from its start, ascending; <paramref name="onReached"/> is told
    /// each cue's index as its pause is asked for, to say its description. Replaces any earlier cues; a movie already
    /// held stays held until it resumes or its hold lapses.</summary>
    public void Arm(IReadOnlyList<double> cueSeconds, Action<int> onReached)
    {
        ArgumentNullException.ThrowIfNull(cueSeconds);
        ArgumentNullException.ThrowIfNull(onReached);
        for (var i = 0; i < cueSeconds.Count; i++)
        {
            if (!double.IsFinite(cueSeconds[i]) || (i > 0 && cueSeconds[i] < cueSeconds[i - 1]))
            {
                throw new ArgumentException("cue times must be finite and ascending", nameof(cueSeconds));
            }
        }
        lock (gate)
        {
            cues = [.. cueSeconds];
            reached = onReached;
            armed = cues.Count > 0;
            next = 0;
            NewMovie();
        }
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
            if (held is null || Lapsed())
            {
                return false;
            }
            continueAsked = true;
            return true;
        }
    }

    /// <summary>One frame of the playing movie <paramref name="id"/>, at <paramref name="seconds"/> into it.</summary>
    public MovieCueAction Frame(int id, double seconds)
    {
        Action<int>? say = null;
        var index = 0;
        lock (gate)
        {
            if (held is { } heldId && heldId != id)
            {
                // Another movie plays: the held one stays held until its limit, then its hold lapses.
                if (!Lapsed())
                {
                    return MovieCueAction.None;
                }
                held = null;
                continueAsked = false;
            }
            if (held is not null)
            {
                if (!continueAsked && on() && now() - heldSince < holdLimitMilliseconds)
                {
                    return MovieCueAction.None;
                }
                held = null;
                continueAsked = false;
                return MovieCueAction.Resume;
            }
            if (!armed || !on())
            {
                return MovieCueAction.None;
            }
            movie ??= id;
            if (movie != id || gamePaused == id || next >= cues.Count || seconds < cues[next])
            {
                return MovieCueAction.None;
            }
            index = next++;
            held = id;
            heldSince = now();
            continueAsked = false;
            say = reached;
        }
        say?.Invoke(index);
        return MovieCueAction.Pause;
    }

    /// <summary>Every call of the movie manager's pause, the mod's own included: a resume of the held movie ends its
    /// hold (the game resumed it, or the mod's own resume came back); a pause the mod didn't ask for holds back the cues
    /// until the game resumes the movie.</summary>
    public void Paused(int id, bool paused)
    {
        lock (gate)
        {
            if (paused)
            {
                if (held != id)
                {
                    gamePaused = id;
                }
                return;
            }
            if (gamePaused == id)
            {
                gamePaused = null;
            }
            if (held == id)
            {
                held = null;
                continueAsked = false;
            }
        }
    }
}
