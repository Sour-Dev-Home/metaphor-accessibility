using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>A described in-engine scene as it plays: <paramref name="Start"/> numbers the scenes started, so a scene
/// played again is a new one, and <paramref name="Lines"/> its lines shown so far.</summary>
public readonly record struct DescribedScene(int Start, int Lines);

/// <summary>Whether a described in-engine scene plays now, so the details key is the mod's between its lines too (#2495).
/// It starts with the scene's card and ends when another event file compiles (<see cref="SceneDescriptions"/>) or when
/// the player is elsewhere, in free roam or a battle, for <see cref="SettleMilliseconds"/>. Free roam reads false
/// through a scene and true soon after it, with no field scene and no battle between
/// (docs/findings/in-engine-scene-start-and-end-reads-logged.md, game build 548ddc95, Steam 18330018).
/// <para>A missed end can't keep the key from the game: at every read the key is the game's while a menu is open, in free
/// roam and in a battle, whether or not the scene has ended; and with no line of the scene for
/// <see cref="QuietLimitMilliseconds"/> of play it goes back to the game until the next one.</para>
/// Polls at most once per <see cref="PollMilliseconds"/>, and only while a described scene plays. Thread-safe.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class DescribedSceneSpan
{
    /// <summary>How long the player must be elsewhere before the scene is over: <see cref="SceneEnds"/>' settle, since
    /// free roam read true for a moment between the lines of one scene (#709).</summary>
    public const long SettleMilliseconds = 1000;

    /// <summary>The least time between two reads of where the player is.</summary>
    public const long PollMilliseconds = 100;

    /// <summary>How long the scene may play on with no line before the key goes back to the game: well past the longest
    /// silence measured before a scene's first line, about 15 s
    /// (docs/findings/in-engine-scene-start-and-end-reads-logged.md).</summary>
    public const long QuietLimitMilliseconds = 120_000;

    // The most one step counts, so a paused game, which reads no input, doesn't use up the limit.
    private const long LongestStep = 250;

    private readonly Func<DescribedScene?> playing;
    private readonly Func<bool> elsewhere;
    private readonly Func<bool> menuOpen;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();
    private DescribedScene? last;
    private long? lastPoll;
    private long? elsewhereSince;
    private long quiet;
    private bool over;
    private bool open;

    /// <param name="playing">The described scene whose card is in effect, or null for none.</param>
    /// <param name="elsewhere">Whether the player roams freely or is in a battle.</param>
    /// <param name="menuOpen">Whether a menu is open.</param>
    /// <param name="milliseconds">The clock, in milliseconds.</param>
    public DescribedSceneSpan(
        Func<DescribedScene?> playing, Func<bool> elsewhere, Func<bool> menuOpen, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(playing);
        ArgumentNullException.ThrowIfNull(elsewhere);
        ArgumentNullException.ThrowIfNull(menuOpen);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.playing = playing;
        this.elsewhere = elsewhere;
        this.menuOpen = menuOpen;
        this.milliseconds = milliseconds;
    }

    /// <summary>Whether the details key is the scene's now, asked on each input read; <paramref name="lineUp"/> is whether
    /// the dialogue window holds a message.</summary>
    public bool Playing(bool lineUp)
    {
        var scene = playing();
        lock (gate)
        {
            if (scene?.Start != last?.Start)
            {
                (over, elsewhereSince, lastPoll) = (false, null, null);
            }
            if (scene != last || lineUp)
            {
                quiet = 0;
            }
            last = scene;
            if (scene is null || over)
            {
                return false;
            }
            var now = milliseconds();
            if (lastPoll is { } at && now - at < PollMilliseconds)
            {
                return open;
            }
            var step = lastPoll is { } before ? Math.Min(now - before, LongestStep) : 0;
            lastPoll = now;
            if (elsewhere())
            {
                elsewhereSince ??= now;
                over = now - elsewhereSince >= SettleMilliseconds;
                return open = false;
            }
            elsewhereSince = null;
            if (menuOpen())
            {
                return open = false;
            }
            quiet += step;
            return open = quiet < QuietLimitMilliseconds;
        }
    }
}
