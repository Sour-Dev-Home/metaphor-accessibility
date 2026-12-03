namespace Metaphor.Core.Menus;

/// <summary>What <see cref="MovieStartHold.Step"/> did with one ready check.</summary>
public enum MovieHoldStep
{
    /// <summary>The game's answer passes untouched: not ready, or this movie's hold is over.</summary>
    Pass,

    /// <summary>The movie was found ready for the first time; its hold starts and it is reported not ready.</summary>
    Started,

    /// <summary>The movie is still held and reported not ready.</summary>
    Holding,

    /// <summary>The hold just ended; the game's ready answer passes, so the movie starts.</summary>
    Released,
}

/// <summary>Extensions on <see cref="MovieHoldStep"/>.</summary>
public static class MovieHoldStepExtensions
{
    /// <summary>Whether the hook reports the movie not ready.</summary>
    public static bool Hides(this MovieHoldStep step) => step is MovieHoldStep.Started or MovieHoldStep.Holding;
}

/// <summary>The movie start hold probe (#1356): the game's movie manager starts a 2D movie only once its ready check
/// says yes, and retries each frame while it says no (docs/findings/movie-hold-and-pause-static.md). This decides, for
/// each ready check, whether to report a ready movie not ready, so the movie starts a fixed time late. Each movie is held
/// once, from its first ready answer; a movie id played again is held again. Called from the game thread only.</summary>
public sealed class MovieStartHold
{
    private readonly long holdMilliseconds;
    private readonly Func<long> now;

    // Each movie seen ready: when its hold started, and whether it has been released. Movies can be polled in turn.
    private readonly Dictionary<int, (long Since, bool Released)> movies = [];

    /// <summary>A hold of <paramref name="holdMilliseconds"/>, timed by <paramref name="now"/> in milliseconds.</summary>
    public MovieStartHold(long holdMilliseconds, Func<long> now)
    {
        ArgumentNullException.ThrowIfNull(now);
        this.holdMilliseconds = holdMilliseconds;
        this.now = now;
    }

    /// <summary>One ready check of <paramref name="id"/>, whose game answer is <paramref name="ready"/>.</summary>
    public MovieHoldStep Step(int id, bool ready)
    {
        if (!ready)
        {
            return MovieHoldStep.Pass;
        }
        if (!movies.TryGetValue(id, out var movie))
        {
            movies[id] = (now(), false);
            return MovieHoldStep.Started;
        }
        if (movie.Released)
        {
            return MovieHoldStep.Pass;
        }
        if (now() - movie.Since < holdMilliseconds)
        {
            return MovieHoldStep.Holding;
        }
        movies[id] = (movie.Since, true);
        return MovieHoldStep.Released;
    }

    /// <summary>The game asked <paramref name="id"/> to play, so a later ready check of the same id is a new movie.
    /// </summary>
    public void Played(int id)
    {
        if (movies.TryGetValue(id, out var movie) && movie.Released)
        {
            movies.Remove(id);
        }
    }
}
