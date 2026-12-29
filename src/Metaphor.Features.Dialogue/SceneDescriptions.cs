using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Plays gpu-fleet's scene descriptions (#1563, ADR 0027 and ADR 0031): a scene's card is chosen when the
/// game compiles the scene's message file, named after the scene (<c>event/e01_007_001.msg</c>,
/// docs/findings/event-start-and-voice-end-signals.md). Every text goes through <see cref="DescriptionText"/>, so
/// through the dialogue's cleaner, and into the dialogue history, so the repeat key reads it again.
/// <list type="bullet">
/// <item>In-engine summary: said once, queued behind the scene's first unvoiced line. Over a voiced line nothing is
/// said (ADR 0031): the summary waits for the details key or the next unvoiced line, since the mod can't yet tell
/// when a box's voice ends (#1424). An essential one is said by itself as the scene opens when it fits the silence there
/// (<see cref="SilentOpening"/>, #2495), and then not again at the first unvoiced line.</item>
/// <item>Box descriptions: one starts at the line its label anchors and stays in effect until the next; the details
/// key reads the one in effect, after the summary when the summary hasn't been heard. A second press repeats.</item>
/// <item>Movies: the card is said, queued, when the movie's file compiles (ADR 0027; <see cref="MovieSubtitles"/>
/// follows the same compile, but its fades come only once the movie runs). That compile comes just after the movie's
/// play. A movie with cues, while the movie cue pauses are on, has no card said (<see cref="MovieCardSkipped"/>, #2160:
/// the card summed up the whole movie, ending included); the details key reads the cue reached last. Once another file has compiled and a dialogue line from outside the movie shows, the movie is over and
/// the details key reads the recap.</item>
/// </list>
/// A line belongs to the scene when its label holds the scene's name (<c>MES_e01_007_001_005</c>). An event file with
/// no card ends the scene, so an old description isn't read in a later one.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class SceneDescriptions : IMessageFileObserver, ILineRequestObserver, ILineShownObserver
{
    private readonly IReadOnlyDictionary<string, SceneCard> cards;
    private readonly IMessageLookup messages;
    private readonly DescriptionText text;
    private readonly IAnnouncer automatic;
    private readonly IAnnouncer onKey;
    private readonly DialogueHistory history;
    private readonly Lock gate = new();
    private readonly Dictionary<string, int> showings = new(StringComparer.Ordinal);
    private SceneCard? scene;
    private SceneEntry? inEffect;
    private bool summaryPending;
    // The opening's summary was stopped by a line or a voice: the details key still owes it.
    private bool summaryCut;
    private int scenesStarted;
    private int sceneLines;
    private int eventsStarted;
    private int eventActivity;
    private int movieEvent;
    private bool movieOver;
    private bool fileAfterMovie;
    // The label last requested, until the window shows it: the request and the showing are one box (as DialogueLines).
    private string? requested;

    /// <param name="cards">The scene cards by scene.</param>
    /// <param name="messages">The game's messages, to find a shown line's label and text.</param>
    /// <param name="text">Cleans each description.</param>
    /// <param name="automatic">Where what plays by itself is said: the summary and a movie's card.</param>
    /// <param name="onKey">Where the details key's reading is said.</param>
    /// <param name="history">The dialogue history, so the repeat key reads a description again.</param>
    public SceneDescriptions(
        IReadOnlyDictionary<string, SceneCard> cards, IMessageLookup messages, DescriptionText text,
        IAnnouncer automatic, IAnnouncer onKey, DialogueHistory history)
    {
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(automatic);
        ArgumentNullException.ThrowIfNull(onKey);
        ArgumentNullException.ThrowIfNull(history);
        this.cards = cards;
        this.messages = messages;
        this.text = text;
        this.automatic = automatic;
        this.onKey = onKey;
        this.history = history;
    }

    /// <summary>Whether descriptions are said now; off, the scene is still followed but nothing is cleaned or said, so
    /// the hero name isn't read. On when omitted.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>The capture probe (#1019, dev mode): told a <see cref="SceneProbe"/> line as a card is chosen, as
    /// each line of its scene plays and as a movie ends. None when omitted.</summary>
    public Action<string>? Probe { get; init; }

    /// <summary>Told each description said, with its scene and entries, for the flag key (#1021). None when omitted.
    /// </summary>
    public Action<string, IReadOnlyList<SceneEntry>>? Said { get; init; }

    /// <summary>Called after a description where a tip may follow it: not after a silent opening's summary (#2495), as the
    /// scene's first voice may be next. None when omitted.</summary>
    public Action? TipMayFollow { get; init; }

    /// <summary>Says an essential summary in the scene's silent opening (#2495); never when omitted.</summary>
    public SilentOpening? Opening { get; init; }

    /// <summary>The in-engine scene whose card is in effect and has something to read, for
    /// <see cref="DescribedSceneSpan"/>; null with none, or a movie.</summary>
    public DescribedScene? Playing
    {
        get
        {
            lock (gate)
            {
                return scene is { Kind: SceneKind.Event } card && card.Entries.Any(entry => entry.Type is "orientation" or "box")
                    ? new(scenesStarted, sceneLines)
                    : null;
            }
        }
    }

    /// <summary>The last scene or movie started, described or not (#2519), for a second <see cref="DescribedSceneSpan"/>:
    /// each line and each movie cue counts as its activity; null before the first.</summary>
    public DescribedScene? AnyPlaying
    {
        get
        {
            lock (gate)
            {
                return eventsStarted == 0 ? null : new(eventsStarted, eventActivity);
            }
        }
    }

    /// <summary>Whether a movie's text is there to read with no window up (#2519): while it plays its card, as when it
    /// doesn't pause for its cues, and once it is over its recap, for as long as the key reads that with a window up. A
    /// cue already heard isn't: between cues there is nothing for that part, and it would be read over the actors.
    /// </summary>
    public bool MovieCardReady
    {
        get
        {
            lock (gate)
            {
                return scene is { Kind: SceneKind.Movie } card && inEffect is not null
                    && (movieOver ? inEffect == card.Recap : inEffect == card.Card && movieEvent == eventsStarted);
            }
        }
    }

    /// <summary>Tells the player the details key found nothing to read (#2519).</summary>
    public Action? Nothing { get; init; }

    /// <summary>Chooses the card of the scene whose file compiled. An event file with no card ends the scene; any other
    /// file with none changes nothing but counts as a file after a movie.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var name = Path.GetFileNameWithoutExtension(file.Path);
        var eventFile = file.Path.Replace('\\', '/').Contains("event/", StringComparison.OrdinalIgnoreCase);
        var described = cards.TryGetValue(name, out var card);
        var untouched = card is not null && Untouched(file);
        if (eventFile || described)
        {
            // Another scene starts: the last one's opening is over.
            Opening?.Over();
        }
        // The boot movie already described once plays as the game's own, so the key does nothing there either.
        if ((eventFile || described) && !untouched)
        {
            lock (gate)
            {
                eventsStarted++;
                eventActivity = 0;
            }
        }
        if (card is null || untouched)
        {
            if (eventFile && !described)
            {
                Probe?.Invoke(SceneProbe.NoCard(name));
            }
            lock (gate)
            {
                fileAfterMovie = true;
                if (eventFile && scene?.Kind == SceneKind.Event)
                {
                    scene = null;
                    inEffect = null;
                    summaryPending = summaryCut = false;
                }
            }
            return;
        }
        var skipped = card.Kind == SceneKind.Movie && MovieCardSkipped(card);
        lock (gate)
        {
            scene = card;
            showings.Clear();
            requested = null;
            movieOver = false;
            fileAfterMovie = false;
            inEffect = card.Kind == SceneKind.Movie ? skipped ? null : card.Card : card.Orientation;
            summaryPending = card.Kind == SceneKind.Event && card.Orientation is not null;
            summaryCut = false;
            scenesStarted++;
            movieEvent = card.Kind == SceneKind.Movie ? eventsStarted : 0;
            sceneLines = 0;
        }
        Probe?.Invoke(SceneProbe.Card(card));
        if (Opening is { } opening && card is { Kind: SceneKind.Event, Orientation: { Detail: false, Room: { } room } summary }
            && On())
        {
            opening.Plan(card.Scene, text.Clean(summary.Text), room);
            Poll();
        }
        if (card.Kind == SceneKind.Movie && card.Card is { } movieCard && !skipped)
        {
            Say(automatic, card.Scene, [movieCard], interrupt: false);
        }
    }

    /// <summary>Whether the file compiled plays as if its scene had no card (#2160: the boot movie once described,
    /// <see cref="BootMovieOnce"/>); no when unset.</summary>
    public Func<MessageFileCompiled, bool> Untouched { get; init; } = _ => false;

    /// <summary>Whether a movie's card goes unsaid, its cues describing it instead (#2160,
    /// <see cref="MovieCueDescriptions.CardSkipped"/>); no when unset.</summary>
    public Func<SceneCard, bool> MovieCardSkipped { get; init; } = _ => false;

    /// <summary>Whether a line the window keeps for later is said at its show (#1759), so the summary that follows it waits
    /// for that too; no when unset.</summary>
    public Func<bool> LinesWait { get; init; } = () => false;

    public void Observe(LineRequested line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Kind != 0 || (line.LineStillUp && LinesWait()))
        {
            return;
        }
        LineComes();
        if (messages.Find(line.Label) is { } message)
        {
            Line(message, shown: false);
        }
    }

    public void Observe(LineShown line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Kind != 0 || (line.Deferred && LinesWait()))
        {
            return;
        }
        LineComes();
        if (messages.FindByLabelHash(line.LabelHash) is { } message)
        {
            Line(message, shown: true);
        }
    }

    /// <summary>On each input read: says a silent opening's summary once no voice plays, and stops it when one starts
    /// (<see cref="SilentOpening.Poll"/>).</summary>
    public void Poll()
    {
        if (On() && Opening?.Poll(SayOpening) == true)
        {
            OweSummary();
        }
    }

    // A line shows, and its voice comes with it: an opening's summary still being said is stopped.
    private void LineComes()
    {
        if (Opening?.Over() == true)
        {
            OweSummary();
        }
    }

    private void OweSummary()
    {
        lock (gate)
        {
            summaryCut = true;
        }
    }

    private void SayOpening()
    {
        SceneCard? card;
        lock (gate)
        {
            card = summaryPending ? scene : null;
            summaryPending = false;
        }
        if (card?.Orientation is { } summary)
        {
            Say(Opening!.Announcer, card.Scene, [summary], interrupt: false, tip: false);
        }
    }

    /// <summary>The details key: reads the description in effect, after the summary when it is still unheard.</summary>
    public void Details()
    {
        if (!On())
        {
            return;
        }
        Opening?.Asked();
        List<SceneEntry> parts = [];
        string? sceneName;
        lock (gate)
        {
            sceneName = scene?.Scene;
            if ((summaryPending || summaryCut) && scene?.Orientation is { } summary)
            {
                parts.Add(summary);
                summaryPending = summaryCut = false;
            }
            if (inEffect is { } entry && !parts.Contains(entry))
            {
                parts.Add(entry);
            }
        }
        if (parts.Count == 0)
        {
            Nothing?.Invoke();
            return;
        }
        Say(onKey, sceneName ?? "", parts, interrupt: true);
    }

    /// <summary>A movie cue reached (#1018, <see cref="MovieCueDescriptions"/>): says it at once, as the movie pauses
    /// for it, through the cleaner and the history like every description, a detail as the details key's
    /// reading, since the player asked for it (#2489); until the movie is over the details key reads it again while a
    /// dialogue window is open.</summary>
    public void Cue(string sceneName, SceneEntry cue)
    {
        ArgumentNullException.ThrowIfNull(cue);
        lock (gate)
        {
            eventActivity++;
            if (scene is { Kind: SceneKind.Movie } card && !movieOver
                && string.Equals(card.Scene, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                inEffect = cue;
            }
        }
        Say(cue.Detail ? onKey : automatic, sceneName, [cue], interrupt: true);
    }

    private void Line(GameMessage message, bool shown)
    {
        var label = SceneCards.Plain(message.Label);
        SceneEntry? summary = null;
        string? probe = null;
        string sceneName;
        lock (gate)
        {
            eventActivity++;
            // The request and the window's showing of one line arrive both; the showing is the same box.
            var already = shown && requested == label;
            requested = shown ? null : label;
            if (scene is not { } card || already)
            {
                return;
            }
            sceneName = card.Scene;
            var ours = label.Contains(card.Scene, StringComparison.OrdinalIgnoreCase);
            if (card.Kind == SceneKind.Movie)
            {
                // A line from the box still open as the movie's file compiles isn't the movie's end.
                if (!ours && !movieOver && fileAfterMovie)
                {
                    movieOver = true;
                    inEffect = card.Recap;
                    probe = SceneProbe.MovieOver(card.Scene, card.Recap);
                }
            }
            else if (ours)
            {
                var showing = showings[label] = showings.GetValueOrDefault(label) + 1;
                var box = card.Box(label, showing);
                if (box is not null)
                {
                    inEffect = box;
                }
                probe = SceneProbe.Line(card.Scene, label, showing, box);
                sceneLines++;
                if (summaryPending && !VoiceClips.ReadsTheWholeLine(message.Text))
                {
                    summaryPending = false;
                    summary = card.Orientation;
                }
            }
        }
        if (probe is not null)
        {
            Probe?.Invoke(probe);
        }
        if (summary is not null)
        {
            Say(automatic, sceneName, [summary], interrupt: false);
        }
    }

    private void Say(IAnnouncer announcer, string sceneName, IReadOnlyList<SceneEntry> entries, bool interrupt, bool tip = true)
    {
        if (!On())
        {
            return;
        }
        var said = string.Join(" ", entries.Select(entry => text.Clean(entry.Text)).Where(part => part.Length > 0));
        if (said.Length == 0)
        {
            return;
        }
        history.Add(said);
        announcer.Announce(new Announcement(said, interrupt));
        Said?.Invoke(sceneName, entries);
        if (tip)
        {
            TipMayFollow?.Invoke();
        }
    }
}
