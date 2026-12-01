namespace Metaphor.Core.Cues;

/// <summary>A feature that hears the game's own sound cues (#809).</summary>
public interface IGameCueObserver
{
    /// <summary>The game set <paramref name="cue"/> to play next.</summary>
    void Played(int cue);
}

/// <summary>Hands the game's own sound cues, as its <c>criAtomExPlayer_SetCueId</c> hook reads them, to the features
/// that hear them (#809). That hook is development-only, so nothing reaches here in a Release build. Observers join on
/// the start-up thread before any hook goes in; after that it is only read, from any game thread.</summary>
public sealed class GameCues
{
    private readonly List<(IGameCueObserver Observer, Func<bool> Wanted)> observers = [];

    /// <summary>Whether any feature hears the cues right now (none, or each one's setting off).</summary>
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

    /// <summary>Adds an observer, which hears cues only while <paramref name="wanted"/> says so: the feature's
    /// setting, which can change while the game runs.</summary>
    public void Observe(IGameCueObserver observer, Func<bool> wanted)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentNullException.ThrowIfNull(wanted);
        observers.Add((observer, wanted));
    }

    /// <summary>The game set <paramref name="cue"/> to play: each wanting observer hears it.</summary>
    public void Played(int cue)
    {
        foreach (var (observer, wanted) in observers)
        {
            if (wanted())
            {
                observer.Played(cue);
            }
        }
    }
}
