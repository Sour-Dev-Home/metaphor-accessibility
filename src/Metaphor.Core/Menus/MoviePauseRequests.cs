namespace Metaphor.Core.Menus;

/// <summary>What the hooks call on <see cref="MoviePauseRequests"/>: a port the recording decorates (#1872). The dev
/// event hold probe joins as an observer through it.</summary>
public interface IMoviePauseRequests
{
    /// <inheritdoc cref="MoviePauseRequests.Any"/>
    bool Any { get; }

    /// <inheritdoc cref="MoviePauseRequests.Observe"/>
    void Observe(IMoviePauseObserver observer, Func<bool>? wanted = null);

    /// <inheritdoc cref="MoviePauseRequests.Requested"/>
    void Requested(int? value);
}

/// <summary>A feature that hears the cutscene skip menu open (#809).</summary>
public interface IMoviePauseObserver
{
    /// <summary>The skip menu was asked to show.</summary>
    void Opened();
}

/// <summary>Hands the cutscene skip menu's requests to the features that hear it (#809). The game sends the menu's
/// component (<c>UUIC_Common_MoviePause</c>) a request holding one byte; on 1 its handler shows the layout with no
/// animation, and on anything else, or none, it closes a shown layout with animation 4768, which the by-ear session of
/// 2026-11-23 heard as the close (docs/findings/movie-pause-open-static.md). The static reading took a request of
/// <see cref="Show"/> for the open, but by ear on 2026-11-24 (Steam 18330018) every one landed after the A press that
/// closes the menu, so no feature observes it until the open is pinned. Observers join on the start-up thread before any hook goes in; after that it is only read, from any game
/// thread.</summary>
public sealed class MoviePauseRequests : IMoviePauseRequests
{
    /// <summary>The request's value that shows the menu.</summary>
    public const int Show = 1;

    private readonly List<(IMoviePauseObserver Observer, Func<bool> Wanted)> observers = [];

    /// <summary>Whether any feature hears the menu right now: none (or each one's setting off), and the hook reads
    /// nothing without dev mode (#864).</summary>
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

    /// <summary>Adds an observer of the menu's open, which hears it only while <paramref name="wanted"/> says so (always,
    /// when null): the feature's setting, which can change while the game runs.</summary>
    public void Observe(IMoviePauseObserver observer, Func<bool>? wanted = null)
    {
        ArgumentNullException.ThrowIfNull(observer);
        observers.Add((observer, wanted ?? (() => true)));
    }

    /// <summary>A request with <paramref name="value"/>, null when it held none or was unreadable: on
    /// <see cref="Show"/> each observer hears the menu open.</summary>
    public void Requested(int? value)
    {
        if (value != Show)
        {
            return;
        }
        foreach (var (observer, wanted) in observers)
        {
            if (wanted())
            {
                observer.Opened();
            }
        }
    }
}
