using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Spoken story dialogue (#52): each line shown in the dialogue box is announced as "Name: line" on a
/// conversation's first line, when the speaker changes and on the first line after a choice, and as the line alone
/// while the same speaker continues or when there's no speaker (#539, #740), interrupting the line before. A voiced line follows the "Voiced lines" setting
/// (#57, #104); the history (#126) keeps every line in full whatever is said. With
/// <see cref="DialogueFeature.SpeakerOncePerScene"/> on (#1408), a voiced line names its speaker only the first time they
/// talk in the scene, and the window closing doesn't end the conversation; <see cref="EndScene"/> does.</summary>
[FeatureSetting<DialogueFeature>(
    DialogueFeature.Dialogue, DialogueFeature.ChoiceCount, DialogueFeature.ChoiceDelay,
    DialogueFeature.SpeakerOncePerScene)]
public sealed class DialogueAnnouncer
{
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> choiceCountOn;
    private readonly Func<bool> choiceDelayOn;
    private readonly DialogueHistory history;
    private readonly Func<VoicedLinesMode> voicedLines;
    private readonly Func<VoiceLanguage> voiceLanguage;
    private readonly ShownLine? shown;
    private readonly Lock gate = new();
    private readonly TimeProvider time;
    private bool started;
    private string? lastSpeaker;
    // A choice opened since the last line, so the next line says its speaker even if unchanged (#740).
    private bool afterChoice;
    // The speakers who have talked in this scene (#1408), cleared by EndScene.
    private readonly HashSet<string> sceneSpeakers = new(StringComparer.Ordinal);
    // A choice's options waiting for its window to open, and the timer that says them if it never does (#744).
    private string? heldOptions;
    private bool holding;
    private ITimer? fallback;
    private int holdId;
    private long breaks;

    // The day count waiting for its card to close (#2528).
    private string? heldCount;
    private int countId;
    private ITimer? countFallback;

    /// <summary>How long held options wait for their window to open before they are said anyway.</summary>
    public static readonly TimeSpan HoldLimit = TimeSpan.FromSeconds(8);

    /// <summary>Counts the breaks in a conversation (#1989): a scene or conversation ending, and a choice's options
    /// offered. A line shown again after a break is a new showing, not the game's late repeat.</summary>
    public long Breaks
    {
        get
        {
            lock (gate)
            {
                return breaks;
            }
        }
    }

    /// <summary>The time it was made with, the mod's clock (#1872), for the lines said through it.</summary>
    public TimeProvider Time => time;

    /// <param name="announcer">Where lines are said.</param>
    /// <param name="cleaner">Turns the game's text into what is said.</param>
    /// <param name="history">Where every line is recorded in full, spoken or not.</param>
    /// <param name="timeProvider">Times <see cref="HoldLimit"/>: the mod's clock (#1872).</param>
    /// <param name="voicedLines">The "Voiced lines" mode now, read on every line so a change applies at once; the full
    /// line when omitted.</param>
    /// <param name="voiceLanguage">The voice language now, for Auto; unknown when omitted.</param>
    /// <param name="choiceCountOn">Whether a choice says its count (<see cref="DialogueFeature.ChoiceCount"/>) rather than
    /// every option; on when omitted.</param>
    /// <param name="choiceDelayOn">Whether a choice's options wait for the select window
    /// (<see cref="DialogueFeature.ChoiceDelay"/>) rather than follow the prompt at once; on when omitted.</param>
    /// <param name="shown">Where each line is recorded as the one on screen, spoken or not (#879); none when
    /// omitted.</param>
    public DialogueAnnouncer(
        IAnnouncer announcer,
        TextCleaner cleaner,
        DialogueHistory history,
        TimeProvider timeProvider,
        Func<VoicedLinesMode>? voicedLines = null,
        Func<VoiceLanguage>? voiceLanguage = null,
        Func<bool>? choiceCountOn = null,
        Func<bool>? choiceDelayOn = null,
        ShownLine? shown = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.shown = shown;
        this.choiceDelayOn = choiceDelayOn ?? (() => true);
        time = timeProvider;
        this.choiceCountOn = choiceCountOn ?? (() => true);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(history);
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.history = history;
        this.voicedLines = voicedLines ?? (() => VoicedLinesMode.FullLine);
        this.voiceLanguage = voiceLanguage ?? (() => VoiceLanguage.Unknown);
    }

    /// <summary>When a line says its speaker (#664, <see cref="DialogueSettings.SpeakerNames"/>), read on every line; on
    /// change when unset.</summary>
    public Func<SpeakerNameLevel> SpeakerNames { get; init; } = () => SpeakerNameLevel.OnChange;

    /// <summary>Where a day count held for the window's close is said (#2528): not the window's own speech, which that
    /// close stops (#676). The lines' announcer when unset.</summary>
    public IAnnouncer? AfterWindow { get; init; }

    /// <summary>Whether names are kept per scene (#1408, <see cref="DialogueFeature.SpeakerOncePerScene"/>), read on
    /// every line and window close; off when omitted.</summary>
    public Func<bool> OncePerScene { get; init; } = () => false;

    /// <summary>Ends the scene (#1408): the next line counts as a first, and every speaker is named again.</summary>
    public void EndScene()
    {
        lock (gate)
        {
            started = false;
            lastSpeaker = null;
            sceneSpeakers.Clear();
            breaks++;
        }
    }

    /// <summary>Announces a line as the game stores it, with its speaker as the game stores it (null when none). A line
    /// that cleans to nothing, such as one made only of tags, has nothing to say and isn't announced; a speaker that
    /// cleans to nothing is left out. An unvoiced line is always said in full.</summary>
    public void Show(string? speaker, string line) => Show(speaker, line, interrupt: true);

    /// <summary>As <see cref="Show(string?, string)"/>, with the choice of cutting off what is being said:
    /// <paramref name="interrupt"/> false queues the line behind it, as for a narration notice (#908).</summary>
    public void Show(string? speaker, string line, bool interrupt)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = cleaner.Clean(line);
        if (text.Length == 0)
        {
            return;
        }
        // A count still waiting is said first, and the line after it queues so as not to cut it (#2528).
        interrupt &= !ReleaseCount();
        var name = cleaner.Clean(speaker ?? "");
        var full = name.Length == 0 ? text : $"{name}: {text}";
        // Recorded before the mode is applied, so the history holds the full line even if it goes unspoken (#126).
        // The history keeps the name on every line, so the replay key always says name and line (#539).
        history.Add(full);
        shown?.Record(name, text);
        // The name is said on a conversation's first line and when the speaker changes (#539), not before every window
        // a speaker goes on across (#873). Idea only, from Arcana (https://github.com/ChipsAhoiMcCoy/arcana,
        // ChipsAhoiMcCoy, Zlib; v0.6.0 release notes, tag commit 73db802); no code copied (CREDITS.md).
        // A line is voiced when its message carries a full-reading VOICE clip (#551), the cue the game's own text pairs
        // with the line; no new memory read (#1153). A voiced line whose clip is not a full reading (VoiceClips) counts
        // as unvoiced and keeps its name.
        var voiced = VoiceClips.ReadsTheWholeLine(line);
        var perScene = OncePerScene();
        bool changed;
        lock (gate)
        {
            changed = !started || afterChoice || !string.Equals(lastSpeaker, name, StringComparison.Ordinal);
            // Per scene (#1408), a voiced line names its speaker only the first time they talk in the scene, even after
            // another speaker or a choice; an unvoiced line keeps the rule above.
            if (perScene)
            {
                var firstInScene = sceneSpeakers.Add(name);
                if (voiced)
                {
                    changed = firstInScene;
                }
            }
            started = true;
            afterChoice = false;
            lastSpeaker = name;
        }
        // Who is named (#664): on change as above, every line, or none.
        var named = SpeakerNames() switch
        {
            SpeakerNameLevel.Always => true,
            SpeakerNameLevel.Never => false,
            SpeakerNameLevel.UnvoicedOnly => changed && !voiced,
            _ => changed,
        };
        var said = named ? full : text;
        // A narrator's day card (#2528): the voice says all but the count, so the count is said once the card closes.
        if (!voiced && VoiceClips.UnvoicedCount(line) is { } count && Effective(voicedLines()) != VoicedLinesMode.FullLine)
        {
            HoldCount(cleaner.Clean(count));
            return;
        }
        var mode = voiced ? Effective(voicedLines()) : VoicedLinesMode.FullLine;
        switch (mode)
        {
            case VoicedLinesMode.Nothing:
                return;
            case VoicedLinesMode.NameOnly:
                // A voiced line whose speaker hasn't changed says nothing, even with names always on: there is no line
                // to attach the name to, and saying it alone on every line repeats it over the voice (#1090, #1091).
                if (named && changed && name.Length > 0)
                {
                    announcer.Announce(new Announcement(name, Interrupt: interrupt) { Kind = SpeechKind.Dialogue });
                }
                return;
            default:
                announcer.Announce(new Announcement(said, Interrupt: interrupt) { Kind = SpeechKind.Dialogue });
                return;
        }
    }

    /// <summary>Ends the conversation, so the next line counts as a first and says its speaker (#539), and drops options
    /// still waiting to be said (#744). Called when the dialogue window closes. Per scene (#1408) the game closes the
    /// window between lines, so the speaker is kept until <see cref="EndScene"/>.</summary>
    public void EndConversation()
    {
        var perScene = OncePerScene();
        lock (gate)
        {
            if (!perScene)
            {
                started = false;
                lastSpeaker = null;
                // Off, no scene ends, so speakers from before are forgotten here, not kept for when it's on again.
                sceneSpeakers.Clear();
            }
            afterChoice = false;
            breaks++;
            CancelHeld();
        }
        ReleaseCount();
    }

    // Keeps a card's day count until its window closes, or for HoldLimit when the close is never told.
    private void HoldCount(string count)
    {
        lock (gate)
        {
            heldCount = count;
            var id = ++countId;
            countFallback?.Dispose();
            countFallback = time.CreateTimer(_ => CountTimedOut(id), null, HoldLimit, Timeout.InfiniteTimeSpan);
        }
    }

    // On a timer thread, where an exception nobody catches ends the process.
    private void CountTimedOut(int id)
    {
        try
        {
            ReleaseCount(id);
        }
        catch (Exception)
        {
            // Nothing more to do: the count is lost, as when any announcement fails.
        }
    }

    // Says the waiting count, if any; whether there was one.
    private bool ReleaseCount(int? id = null)
    {
        string? count;
        lock (gate)
        {
            if (heldCount is null || (id is { } expected && expected != countId))
            {
                return false;
            }
            count = heldCount;
            heldCount = null;
            countFallback?.Dispose();
            countFallback = null;
        }
        (AfterWindow ?? announcer).Announce(new Announcement(count, Interrupt: false) { Kind = SpeechKind.Dialogue });
        return true;
    }

    /// <summary>Holds a choice's options until they are on screen (<see cref="Release(int?)"/>), because they appear some
    /// seconds after the line before them (about 4 s in session c, #744), so saying them at once, or after a fixed
    /// delay, is over the line. If the select window is never called they are said after <see cref="HoldLimit"/>.
    /// Options already held are replaced; <see cref="EndConversation"/> drops them.</summary>
    public void Hold(string? options)
    {
        // The hold is its own setting while it is tested (#783); off, the options are said at once as before.
        if (!choiceDelayOn())
        {
            Offer(options);
            return;
        }
        lock (gate)
        {
            CancelHeld();
            heldOptions = options;
            holding = true;
            var id = holdId;
            fallback = time.CreateTimer(_ => ReleaseHeld(id), null, HoldLimit, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Says the held options, if any: they are on screen, and the focus is about to say the first of them.
    /// </summary>
    /// <param name="shown">How many options the screen shows, when known: a masked choice shows fewer than its message
    /// has (#2041), and then the count alone is said.</param>
    public void Release(int? shown = null) => ReleaseHeld(null, shown);

    /// <summary>The choice's select window was called. On a voiced choice that comes with the prompt, and the options
    /// show only when the voice ends, 8.7 s later at new game's first choice
    /// (docs/raw-sources/dialogue-by-ear-session-2026-11-23.md, #814). So held options that have a first option for the
    /// focus to say keep waiting for it (<see cref="Release(int?)"/>), now with no time limit; held options with none
    /// ("Choice") are said now.</summary>
    public void WindowOpened()
    {
        string? options;
        int id;
        lock (gate)
        {
            if (!holding)
            {
                return;
            }
            options = heldOptions;
            id = holdId;
        }
        // Cleaned outside the lock: the cleaner may read names from the game.
        var focusFollows = ChoiceOptions.From(options, cleaner).Count > 0;
        lock (gate)
        {
            if (!holding || id != holdId)
            {
                return;
            }
            if (focusFollows)
            {
                fallback?.Dispose();
                fallback = null;
                return;
            }
        }
        ReleaseHeld(id);
    }

    private void ReleaseHeld(int? id, int? shown = null)
    {
        string? options;
        lock (gate)
        {
            if (!holding || (id is { } expected && expected != holdId))
            {
                return;
            }
            options = heldOptions;
            CancelHeld();
        }
        // May run on a timer thread, where an exception nobody catches ends the process; with an id, from the timer or
        // the window call, the options are dropped as a timer's would be.
        try
        {
            Offer(options, shown);
        }
        catch (Exception) when (id is not null)
        {
            // Nothing more to do: the options are lost, as when any announcement fails.
        }
    }

    // Called with the gate held.
    private void CancelHeld()
    {
        holdId++;
        holding = false;
        heldOptions = null;
        fallback?.Dispose();
        fallback = null;
    }

    /// <summary>Announces a choice's options (#82) from its message as the game stores it, one option per line, as
    /// "Choice, N options" (the options themselves are spoken as focus moves, ChoiceFocus), without cutting off the line
    /// before. A missing message (null), or one whose lines all
    /// clean to nothing, is announced as "Choice". An option of only dots or ellipses (which a screen reader reads as
    /// nothing) is spoken as "silence". When <paramref name="shown"/> says the screen shows another number of them, which
    /// ones isn't known here, so that number is said.</summary>
    public void Offer(string? options, int? shown = null)
    {
        lock (gate)
        {
            afterChoice = true;
            breaks++;
        }
        var lines = ChoiceOptions.From(options, cleaner);
        // The count is its own setting while it is tested (#783); off, every option is read in the one line as before.
        var count = shown is > 0 ? shown.Value : lines.Count;
        var said = count switch
        {
            0 => "Choice",
            _ when !choiceCountOn() && count == lines.Count => $"Choose: {string.Join("; ", lines)}",
            1 => "Choice, 1 option",
            _ => $"Choice, {count} options",
        };
        announcer.Announce(new Announcement(said, Interrupt: false) { Kind = SpeechKind.Dialogue });
    }

    // Auto: the name for English voice; the full line for Japanese voice and while the language is unknown.
    private VoicedLinesMode Effective(VoicedLinesMode mode) =>
        mode != VoicedLinesMode.Auto ? mode
        : voiceLanguage() == VoiceLanguage.English ? VoicedLinesMode.NameOnly
        : VoicedLinesMode.FullLine;
}
