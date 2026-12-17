using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The boot movie is described once ever (#2160, the maintainer's decision): the opening movie's card,
/// <see cref="Scene"/>, plays at every launch before the title, and again while the title sits idle. The first time the
/// mod sees it at the title it is described as any movie, and <see cref="MarkerId"/> is kept with the one-time tips;
/// every later title showing plays untouched, with no summary, hold or cue pauses. A showing once a game has started
/// keeps its full description every time. On game build 548ddc95 (Steam 18330018), in the message logs of the sessions
/// of 2026-11-29, 2026-12-01c, 2026-12-09 and 2026-12-17, <see cref="Scene"/>'s file compiled before PRESS ANY BUTTON,
/// and in those of 2026-11-29 and 2026-11-29b again while the title sat idle, followed there by <c>e00_001_002</c>;
/// after NEW GAME the next event file was <c>e00_002_001</c> each time
/// (docs/findings/movie-start-order-and-focus-pause-session.md). So any other event file marks a game started, and
/// Return to Title's animation (<see cref="TitleReturn.Layout"/>) the title again; whether a game over or another way
/// back to the title plays that animation, and whether the story plays <see cref="Scene"/> after a game has started,
/// are <c>[NEEDS VERIFICATION]</c>: none of those sessions shows them. Each compile is decided once, by whichever of
/// this observer and the descriptions asks first (<see cref="Untouched"/>), so their order doesn't matter.
/// Thread-safe.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class BootMovieOnce : IMessageFileObserver, ILayoutAnimationObserver
{
    /// <summary>The movie that plays at boot and while the title sits idle.</summary>
    public const string Scene = "e01_001_001";

    /// <summary>The marker kept with the one-time tips once the boot movie has been described; it ends in
    /// <see cref="TipStore.MarkerSuffix"/>, so a replay of the tips keeps it.</summary>
    public const string MarkerId = "boot-movie-described" + TipStore.MarkerSuffix;

    // The title's own event files: the boot movie, and what follows it while the title sits idle.
    private static readonly string[] TitleScenes = [Scene, "e00_001_002"];

    private readonly Lock gate = new();
    private readonly Func<bool> on;
    private readonly Func<bool> hasCard;
    private readonly Func<bool> described;
    private readonly Action remember;
    private bool inGame;
    private MessageFileCompiled? decided;
    private bool decidedUntouched;

    /// <param name="on">Whether the descriptions are on: off, a showing is neither described nor remembered.</param>
    /// <param name="hasCard">Whether the boot movie has a card: without one, nothing is described or remembered.</param>
    /// <param name="described">Whether the boot movie has been described before, in any launch.</param>
    /// <param name="remember">Keeps that it has been.</param>
    public BootMovieOnce(Func<bool> on, Func<bool> hasCard, Func<bool> described, Action remember)
    {
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(hasCard);
        ArgumentNullException.ThrowIfNull(described);
        ArgumentNullException.ThrowIfNull(remember);
        this.on = on;
        this.hasCard = hasCard;
        this.described = described;
        this.remember = remember;
    }

    public IReadOnlyCollection<string> Layouts { get; } = [TitleReturn.Layout];

    /// <summary>Whether <paramref name="file"/>'s scene is a title showing of the boot movie already described, to
    /// play as if it had no card. The first ask about a compile decides it; later asks about the same one get the same
    /// answer.</summary>
    public bool Untouched(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var first = false;
        bool result;
        lock (gate)
        {
            if (ReferenceEquals(decided, file))
            {
                return decidedUntouched;
            }
            decided = file;
            result = Decide(file, out first);
            decidedUntouched = result;
        }
        if (first)
        {
            remember();
        }
        return result;
    }

    /// <summary>Hears each compile, so a game's start counts even for a file no description asks about.</summary>
    public void Observe(MessageFileCompiled file) => Untouched(file);

    // Under the gate: whether the file is an untouched boot showing, and whether it is the first described one.
    private bool Decide(MessageFileCompiled file, out bool first)
    {
        first = false;
        if (!file.Path.Replace('\\', '/').Contains("event/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var name = Path.GetFileNameWithoutExtension(file.Path);
        if (!TitleScenes.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            inGame = true;
            return false;
        }
        if (inGame || !string.Equals(name, Scene, StringComparison.OrdinalIgnoreCase) || !on() || !hasCard())
        {
            return false;
        }
        if (described())
        {
            return true;
        }
        first = true;
        return false;
    }

    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == TitleReturn.Layout)
        {
            lock (gate)
            {
                inGame = false;
            }
        }
    }
}
