using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Arms a movie's described moments (#1018, #822's design: pause at a cue, read, resume). When an event file
/// compiles whose card is a movie with <c>cue</c> entries, the movie just played pauses at each cue's time
/// (<see cref="MovieCuePause"/>, through the movie playing step's hook) and the cue's description is said; any other
/// event file drops the cues, so they never land in a movie they don't describe. Once a movie's play has been heard
/// (#2160), its <c>card</c> is a cue at 0 s too: the movie waits on its first frame while the card is said, at the
/// player's pace (ADR 0027), instead of the card being said over the movie's start (<see cref="StartHeld"/>). That the
/// movie's file compiles just after its play, in the 2026-12-17 session both times, is
/// docs/findings/movie-start-order-and-focus-pause-session.md.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.MovieCuePauses)]
public sealed class MovieCueDescriptions : IMessageFileObserver
{
    private readonly IReadOnlyDictionary<string, SceneCard> cards;
    private readonly MovieCuePause pause;
    private readonly Action<string, SceneEntry> say;

    /// <param name="cards">The scene cards by scene.</param>
    /// <param name="pause">The cue pause the movie's hook drives.</param>
    /// <param name="say">Says a cue reached, with its scene.</param>
    public MovieCueDescriptions(
        IReadOnlyDictionary<string, SceneCard> cards, MovieCuePause pause, Action<string, SceneEntry> say)
    {
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(pause);
        ArgumentNullException.ThrowIfNull(say);
        this.cards = cards;
        this.pause = pause;
        this.say = say;
    }

    /// <summary>Whether the file compiled plays as if its scene had no card (#2160: the boot movie once described,
    /// <see cref="BootMovieOnce"/>); no when unset.</summary>
    public Func<MessageFileCompiled, bool> Untouched { get; init; } = _ => false;

    /// <summary>An event file arms its movie's cues, or drops the last ones; any other file changes nothing.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!file.Path.Replace('\\', '/').Contains("event/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var name = Path.GetFileNameWithoutExtension(file.Path);
        if (!cards.TryGetValue(name, out var card) || card.Cues.Count == 0 || Untouched(file))
        {
            pause.Disarm();
            return;
        }
        var held = StartHeld(card);
        var cues = held ? [card.Card!, .. card.Cues] : card.Cues;
        pause.Arm(
            [.. held ? [0.0] : Array.Empty<double>(), .. card.Cues.Select(cue => cue.At!.Value)],
            index => say(card.Scene, cues[index]),
            card.Scene);
    }

    /// <summary>Whether <paramref name="card"/>'s movie waits on its first frame for its card (#2160): the card has
    /// text and the cue pause can hold the start; <see cref="SceneDescriptions"/> then leaves the card to the hold.
    /// </summary>
    public bool StartHeld(SceneCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.Kind == SceneKind.Movie && card.Card is not null && card.Cues.Count > 0 && pause.HoldsMovieStart;
    }
}
