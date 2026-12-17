using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Speaks the line the game asks for by label (#56), and the line it puts in its message window by any other
/// route (#526), looked up in the messages the game has compiled (<see cref="MessageLibrary"/>). A line asked for by
/// label is shown right after, in the same call, so it is spoken once; so is a choice's prompt, which
/// <see cref="DialogueChoices"/> speaks as the choice opens and the window shows next (#541,
/// docs/findings/reply-choice-routes-static.md).</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.Narration, DialogueFeature.VirtueRise)]
public sealed class DialogueLines : ILineRequestObserver, ILineShownObserver, IChoiceRequestObserver
{
    private readonly IMessageLookup messages;
    private readonly DialogueAnnouncer dialogue;
    private readonly Lock gate = new();
    // The label just spoken as requested or as a choice's prompt, until the window shows it.
    private string? requested;

    private readonly TimeProvider time;
    // The label of the line last shown and when, to drop the game's immediate repeat of it (#740).
    private string? lastShown;
    private long lastShownAt;

    /// <summary>A shown line identical to the previous one within this window is the game's own repeat (#740: seen
    /// 37 to 100 ms apart), not a second reading.</summary>
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMilliseconds(300);

    /// <summary>A kind 0 line shown again this long after it was said, with nothing cut or broken since, is the game's late
    /// repeat (#1989: seen 1.9 and 3.4 s apart, the second the real show), not a second reading. Beyond it, or when
    /// anything may have cut the first saying, the line is said again: a line dropped is worse than one said twice.
    /// </summary>
    private static readonly TimeSpan LateRepeatWindow = TimeSpan.FromSeconds(5);

    private readonly ISpeechProgress? progress;
    // The line last said, when, and the speech cuts and conversation breaks then (#1989), to tell a late repeat.
    private string? lastSaid;
    private long lastSaidAt;
    private long lastSaidCuts;
    private long lastSaidBreaks;
    // It was said before its show, after waiting in vain (#1759), so its show is a repeat however late it comes.
    private bool lastSaidUnshown;

    // Kind 2 is read only while this says so (the narration setting, #908); off, it stays silent as before.
    private readonly Func<bool> narrationOn;

    /// <summary>The game-over lines are kind 2 too; <see cref="GameOverScreen"/> speaks them with the screen's words,
    /// so they are left to it.</summary>
    private const string GameOverPrefix = "MES_GAMEOVER_";

    // A Royal Virtue rise says its virtue and amount while this says so (#1720, <see cref="VirtueRise"/>).
    private readonly Func<bool> virtueRiseOn;

    // Puts a line's values in, read as it is asked for or shown (#1974, MessageValues).
    private readonly Func<string, string> fill;

    // A line asked for while the one before it is still up is kept until it shows (#1759) while this says so.
    private readonly Func<bool> waitForShow;
    private readonly EarlyLine early;

    public DialogueLines(
        IMessageLookup messages, DialogueAnnouncer dialogue, TimeProvider? time = null, Func<bool>? narrationOn = null,
        Func<bool>? virtueRiseOn = null, Func<string, string>? fill = null, ISpeechProgress? progress = null,
        Func<bool>? waitForShow = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(dialogue);
        this.messages = messages;
        this.dialogue = dialogue;
        this.time = time ?? dialogue.Time;
        this.narrationOn = narrationOn ?? (() => false);
        this.virtueRiseOn = virtueRiseOn ?? (() => false);
        this.fill = fill ?? (text => text);
        this.progress = progress;
        this.waitForShow = waitForShow ?? (() => false);
        early = new EarlyLine(this.time, SayUnshown);
    }

    /// <summary>Speaks the message with the line's label; says nothing when there is none. A line asked for while the one
    /// before it is still up waits for its show (#1759).</summary>
    public void Observe(LineRequested line)
    {
        ArgumentNullException.ThrowIfNull(line);
        // Only kind 0, the kind a spoken event line was seen with. Kinds 1 and 2 come from the system message,
        // subtitle and narration wrappers (docs/raw-sources/msg-request-functions-2026-11-16.md); what they show is
        // unverified.
        if (line.Kind == 0 && messages.Find(line.Label) is { } message)
        {
            if (line.LineStillUp && waitForShow())
            {
                KeepUntilShown(message, answered: false);
                return;
            }
            var (_, displaced) = TakeEarly(message.Label);
            lock (gate)
            {
                requested = message.Label;
            }
            dialogue.Show(message.Speaker, Filled(message), interrupt: !displaced);
            lock (gate)
            {
                NoteSaid(message.Label);
            }
        }
    }

    private void KeepUntilShown(GameMessage message, bool answered)
    {
        if (early.Keep(message, answered) is { } displaced)
        {
            SayUnshown(displaced);
        }
    }

    // Another line is coming while one is kept: the game has one place for a waiting line, so the kept one may never
    // show. It is said rather than lost, and the coming line follows it. Returns whether the kept line is the coming one,
    // and whether another was said.
    private (bool Same, bool Displaced) TakeEarly(string coming)
    {
        if (early.Take() is not { } kept)
        {
            return (false, false);
        }
        if (kept.Label == coming)
        {
            return (true, false);
        }
        SayUnshown(kept);
        return (false, true);
    }

    // A kept line whose show never came, behind what is being said.
    private void SayUnshown(GameMessage message)
    {
        dialogue.Show(message.Speaker, Filled(message), interrupt: false);
        lock (gate)
        {
            NoteSaid(message.Label);
            lastSaidUnshown = true;
        }
    }

    // Notes the line just said, and the cuts and breaks so far, after the saying itself, which is one of the cuts.
    private void NoteSaid(string label)
    {
        lastSaid = label;
        lastSaidUnshown = false;
        lastSaidAt = time.GetTimestamp();
        lastSaidCuts = progress?.Cuts ?? -1;
        lastSaidBreaks = dialogue.Breaks;
    }

    // Said at the request or an earlier show, and nothing since cut it or broke the conversation (#1989). Never true
    // when the speech can't count its cuts.
    private bool LateRepeat(string label, long now) =>
        lastSaid == label && progress is not null && lastSaidCuts >= 0
        && (lastSaidUnshown || time.GetElapsedTime(lastSaidAt, now) < LateRepeatWindow)
        && progress.Cuts == lastSaidCuts && dialogue.Breaks == lastSaidBreaks;

    /// <summary>Notes the prompt of a choice that opened, when it has a message, as spoken.</summary>
    public void Observe(ChoiceRequested choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (choice.PromptLabel is { } label && messages.Find(label) is { } message)
        {
            // The choice says it now. Another line kept stays kept: the prompt would cut it off, and it follows the
            // prompt's own show instead.
            early.Drop(message.Label);
            lock (gate)
            {
                requested = message.Label;
            }
        }
    }

    /// <summary>Speaks the message whose label hashes to the shown line's, unless it is the line just requested, which
    /// was spoken then, or the game's immediate repeat of the line just shown (#740); says nothing when there is none.
    /// Kind 0, as for requests, and kind 1, the system messages: the save screen's "Save complete" pop-up is one, shown
    /// with no request (#622, docs/raw-sources/save-complete-popup-session-2026-11-22.md). Kind 2, the day count and
    /// the arrival narration (#908, docs/findings/chapter1-silent-text-audit-logged.md), is spoken with no speaker, queued
    /// behind what is being said, when the narration setting is on; the game-over lines in it are left to
    /// <see cref="GameOverScreen"/>. A line the window keeps for later (<see cref="LineShown.Deferred"/>) waits for its
    /// show (#1759, docs/findings/early-line-request-is-deferred-static.md). A Royal Virtue rise names its virtue and amount when that setting is on (#1720).
    /// </summary>
    public void Observe(LineShown line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Kind is not (0 or 1 or 2) || (line.Kind == 2 && !narrationOn())
            || messages.FindByLabelHash(line.LabelHash) is not { } message
            || (line.Kind == 2 && message.Label.StartsWith(GameOverPrefix, StringComparison.Ordinal)))
        {
            return;
        }
        // Not a line already spoken as it was asked for or as a choice's prompt: that one isn't said again at its show.
        if (line.Kind == 0 && line.Deferred && waitForShow() && !Requested(message.Label))
        {
            KeepUntilShown(message, answered: true);
            return;
        }
        // A pop-up (kind 1) or narration (kind 2) says nothing about the line kept, so it stays kept.
        var (waited, displaced) = line.Kind == 0 ? TakeEarly(message.Label) : (false, false);
        lock (gate)
        {
            var already = requested == message.Label;
            requested = null;
            var now = time.GetTimestamp();
            var repeat = (lastShown == message.Label && time.GetElapsedTime(lastShownAt, now) < RepeatWindow)
                || (line.Kind == 0 && LateRepeat(message.Label, now));
            lastShown = message.Label;
            lastShownAt = now;
            if (!waited && (already || repeat))
            {
                return;
            }
        }
        if (line.Kind == 2)
        {
            dialogue.Show(null, Filled(message), interrupt: false);
            NoteSaidLocked(message.Label);
            return;
        }
        var rise = virtueRiseOn() ? VirtueRise.Fill(message, line.Numbers, messages) : null;
        dialogue.Show(message.Speaker, rise ?? Filled(message), interrupt: !displaced);
        NoteSaidLocked(message.Label);
    }

    private bool Requested(string label)
    {
        lock (gate)
        {
            return requested == label;
        }
    }

    private void NoteSaidLocked(string label)
    {
        lock (gate)
        {
            NoteSaid(label);
        }
    }

    // A rise's amount is its own setting's (#1720), so it is never filled here.
    private string Filled(GameMessage message) => VirtueRise.Is(message) ? message.Text : fill(message.Text);
}
