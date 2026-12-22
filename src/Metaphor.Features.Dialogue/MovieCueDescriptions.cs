using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Arms a movie's described moments (#1018, #822's design: pause at a cue, read, resume). When an event file
/// compiles whose card is a movie with <c>cue</c> entries, the movie just played pauses at each cue's time
/// (<see cref="MovieCuePause"/>, through the movie playing step's hook) and the cue's description is said, except at a
/// <see cref="SceneEntry.Detail"/> cue, which pauses and is said only when the details key asks (#2489); any other
/// event file drops the cues, so they never land in a movie they don't describe. A movie with cues has no card said
/// before it and no hold at its start (<see cref="CardSkipped"/>, #2160, the maintainer's decision of 2026-12-18): the
/// card summed up the whole movie, ending included; it plays and waits at its first essential cue, if any, and the
/// recap stays on the details key once it is over.</summary>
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
        var cues = card.Cues;
        pause.Arm(
            [.. cues.Select(cue => cue.At!.Value)], index => say(card.Scene, cues[index]), card.Scene,
            index => cues[index].Detail);
    }

    /// <summary>Whether <paramref name="card"/>'s card goes unsaid before its movie (#2160): a movie with cues, while the
    /// cue pauses are on, is described at its cues instead; <see cref="SceneDescriptions"/> then says no card and keeps
    /// the details key to the cue reached last. Off, the card is said as for a movie with no cues.</summary>
    public bool CardSkipped(SceneCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.Kind == SceneKind.Movie && card.Cues.Count > 0 && pause.IsOn;
    }
}
