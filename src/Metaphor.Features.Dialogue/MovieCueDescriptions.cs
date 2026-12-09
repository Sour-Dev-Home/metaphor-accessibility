using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Arms a movie's described moments (#1018, #822's design: pause at a cue, read, resume). When an event file
/// compiles whose card is a movie with <c>cue</c> entries, the next movie to play pauses at each cue's time
/// (<see cref="MovieCuePause"/>, through the movie playing step's hook) and the cue's description is said; any other
/// event file drops the cues, so they never land in a movie they don't describe. That the movie playing next is the one
/// whose file compiled last, as <see cref="SceneDescriptions"/> assumes for its card, is <c>[NEEDS VERIFICATION]</c>
/// by ear.</summary>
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

    /// <summary>An event file arms its movie's cues, or drops the last ones; any other file changes nothing.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!file.Path.Replace('\\', '/').Contains("event/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        if (!cards.TryGetValue(Path.GetFileNameWithoutExtension(file.Path), out var card) || card.Cues.Count == 0)
        {
            pause.Disarm();
            return;
        }
        var cues = card.Cues;
        pause.Arm([.. cues.Select(cue => cue.At!.Value)], index => say(card.Scene, cues[index]));
    }
}
