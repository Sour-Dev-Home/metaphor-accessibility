namespace Metaphor.Core.Menus;

/// <summary>What the movie pause hook calls on <see cref="MoviePauseCalls"/>: a port the recording decorates (#1872).
/// </summary>
public interface IMoviePauseCalls
{
    /// <inheritdoc cref="MoviePauseCalls.Any"/>
    bool Any { get; }

    /// <inheritdoc cref="MoviePauseCalls.Paused"/>
    void Paused(int id, bool paused);
}

/// <summary>A feature that hears the movie manager pause or resume a movie (#1540).</summary>
public interface IMoviePauseCallObserver
{
    /// <summary>The game paused (<paramref name="paused"/>) or resumed the movie <paramref name="id"/>.</summary>
    void Paused(int id, bool paused);
}

/// <summary>Hands the movie manager's pause calls, <c>0x148d2d0 (u32 id, u8 on)</c>, to the features that hear them
/// (#1540). The Skip? menu's open calls it with 1 and its close with 0 (docs/findings/movie-hold-and-pause-static.md),
/// whatever opened the menu: the Debug log of 2026-12-04b (Steam 18330018) has it at each Start, Escape and mouse-click
/// open. Other pauses come too: in that log ids 3, 4 and 5 paused together with no menu, as the game window lost focus
/// [NEEDS VERIFICATION]. Observers join on the start-up thread before any hook goes in; after that it is only read,
/// from any game thread.</summary>
public sealed class MoviePauseCalls : IMoviePauseCalls
{
    private readonly List<(IMoviePauseCallObserver Observer, Func<bool> Wanted)> observers = [];

    /// <summary>Whether any feature hears the pauses right now (none, or each one's setting off).</summary>
    public bool Any
    {
        get
        {
            foreach (var (_, wanted) in observers)
            {
                if (wanted())
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>Adds an observer, which hears pauses only while <paramref name="wanted"/> says so: the feature's
    /// setting, which can change while the game runs.</summary>
    public void Observe(IMoviePauseCallObserver observer, Func<bool> wanted)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentNullException.ThrowIfNull(wanted);
        observers.Add((observer, wanted));
    }

    /// <summary>The game paused (<paramref name="paused"/>) or resumed the movie <paramref name="id"/>: each wanting
    /// observer hears it.</summary>
    public void Paused(int id, bool paused)
    {
        foreach (var (observer, wanted) in observers)
        {
            if (wanted())
            {
                observer.Paused(id, paused);
            }
        }
    }
}
