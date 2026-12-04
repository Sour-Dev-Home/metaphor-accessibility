using System.Globalization;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Input;

/// <summary>The dialogue hold probe (#1512, for ADR 0031's descriptions): can the mod keep the next dialogue box back
/// while it speaks? On an open text box that is not a choice, the first advance press (pad A, keyboard Enter or Space)
/// is kept from the game while <c>say</c> speaks a test line, once <c>voicePlaying</c> says the box's voice has ended
/// (at most <see cref="VoiceWaitCapMilliseconds"/> after the press), and for the hold from then. A second press during
/// the hold, or the hold ending, lets the next press through; the second press reaches the game as two presses, cut by
/// one read with it kept, so it also advances a box whose text is still filling in. It never replays the withheld
/// press: a press still held when the hold ends stays kept until let go. One hold per box: a box is re-armed by a new line shown or by the window opening again.
/// Never during a choice (a choice or select window opened since the last line), while <c>excluded</c> says so (the
/// menus or the settings menu), or with the window closed or unread. A press is an up-to-down edge of the confirm
/// held on any pad or the keyboard together, so a mirrored second pad can't count as the second press. Every hold,
/// release and box that ends with no press (auto-advance) goes to <c>log</c>. Development-only and opt-in (the hook
/// layer wires it); locked, as the pad and keyboard reads may come on different threads.</summary>
public sealed class DialogueAdvanceHold :
    IWindowInputControls, IChoiceRequestObserver, ISelectRequestObserver, ILineShownObserver
{
    /// <summary>The game's own bit for A in the pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// </summary>
    public const int A = 0x4000;

    /// <summary>The hold when the opt-in file names none.</summary>
    public const int DefaultSeconds = 3;

    /// <summary>The longest hold the file may name.</summary>
    public const int MaxSeconds = 60;

    // Enter and Space: the keyboard's confirm (Space as on the game-over screen, #623; Enter's code is in
    // docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). That both advance a dialogue box is [NEEDS VERIFICATION],
    // and so is whether dropping Enter from the key list holds the box: the hook leaves Enter's fixed-key mask bit set
    // (KeyboardReadHook), so the by-ear test checks it (#1512).
    private const int EnterKey = 0x0D;
    private const int SpaceKey = 0x20;
    private const int KeyboardSource = -1;

    /// <summary>The longest the test line waits for the box's voice, from the withheld press.</summary>
    public const int VoiceWaitCapMilliseconds = 15_000;

    private readonly int seconds;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> excluded;
    private readonly Func<bool> voicePlaying;
    private readonly Action say;
    private readonly Action<string> log;
    private readonly Lock gate = new();
    private readonly HashSet<int> held = [];
    private long? window;
    private bool open;
    private bool choice;
    private bool armed;
    private bool pressedThisBox;
    private bool holding;
    private bool keepUntilLetGo;
    private long heldAt;
    private bool said;
    private bool waitedForVoice;
    private long saidAt;
    private string? line;
    // Bumped on every new line, choice and window open or close, so the second press's second edge sees the box move.
    private int box;
    private SecondEdge edge;
    private int edgeSource;
    private int edgeBox;

    /// <param name="seconds">How long a press is held, from the test line's start.</param>
    /// <param name="milliseconds">The clock.</param>
    /// <param name="excluded">Whether a screen over the box (the menus, the settings menu) rules out a hold.</param>
    /// <param name="voicePlaying">Whether the box's voice still plays; asked on every read, so it can sample.</param>
    /// <param name="say">Speaks the test line once the box's voice ends.</param>
    /// <param name="log">Takes each log line.</param>
    public DialogueAdvanceHold(
        int seconds, Func<long> milliseconds, Func<bool> excluded, Func<bool> voicePlaying, Action say,
        Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(excluded);
        ArgumentNullException.ThrowIfNull(voicePlaying);
        ArgumentNullException.ThrowIfNull(say);
        ArgumentNullException.ThrowIfNull(log);
        this.seconds = seconds;
        this.milliseconds = milliseconds;
        this.excluded = excluded;
        this.voicePlaying = voicePlaying;
        this.say = say;
        this.log = log;
    }

    // The second press's second edge: the game drops it on the read after (Gap) and takes it again on the next (Send).
    private enum SecondEdge
    {
        None,
        Gap,
        Send,
    }

    /// <summary>The hold the opt-in file's <paramref name="text"/> names: whole seconds from 1 to
    /// <see cref="MaxSeconds"/>, else <see cref="DefaultSeconds"/>.</summary>
    public static int Seconds(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
        value is > 0 and <= MaxSeconds
            ? value
            : DefaultSeconds;

    public void WindowRead(long? currentMessage)
    {
        var nowOpen = currentMessage is { } message && message != 0;
        string? note = null;
        lock (gate)
        {
            if (open && !nowOpen)
            {
                note = holding ? Release("window-closed") : null;
                if (!pressedThisBox)
                {
                    note = Line("closed with no press");
                }
                choice = false;
                line = null;
            }
            else if (!open && nowOpen)
            {
                armed = true;
                pressedThisBox = false;
            }
            if (open != nowOpen)
            {
                box++;
            }
            open = nowOpen;
            window = currentMessage;
        }
        Tell(note, null);
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            // A pad that stops reporting counts as let go, so it can't keep every later press from being one.
            Read(pad, false);
            return buttons;
        }
        return Read(pad, (buttons & A) != 0) ? buttons & ~A : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var confirm = keys.Contains(EnterKey) || keys.Contains(SpaceKey);
        return Read(KeyboardSource, confirm) && confirm ? [.. keys.Where(key => key is not EnterKey and not SpaceKey)]
            : keys;
    }

    public void Observe(ChoiceRequested choice) => ChoiceOpened();

    public void Observe(SelectRequested window) => ChoiceOpened();

    public void Observe(LineShown line)
    {
        ArgumentNullException.ThrowIfNull(line);
        string? note;
        lock (gate)
        {
            // The game shows a line on its choice path too (docs/raw-sources/msg-window-show-line-2026-11-20.md), and
            // whether that comes after the choice event is [NEEDS VERIFICATION]: a choice ends only on a line after a
            // press made on it, or on the window closing.
            if (choice && !pressedThisBox)
            {
                return;
            }
            note = holding ? Release("next-line") : null;
            if (open && !pressedThisBox && this.line is not null)
            {
                note = Line("next line with no press");
            }
            this.line = line.LabelHash;
            box++;
            choice = false;
            armed = true;
            pressedThisBox = false;
        }
        Tell(note, null);
    }

    private void ChoiceOpened()
    {
        string? note;
        lock (gate)
        {
            choice = true;
            box++;
            pressedThisBox = false;
            note = holding ? Release("choice") : null;
        }
        Tell(note, null);
    }

    // One read of the confirm on a source; whether the game is kept from it.
    private bool Read(int source, bool confirmHeld)
    {
        string? note = null;
        string? edgeNote = null;
        string? sayNote = null;
        bool keep;
        lock (gate)
        {
            var now = milliseconds();
            // Asked on every read, so a sampling clock sees the voice start.
            var playing = voicePlaying();
            var before = held.Count > 0;
            if (confirmHeld)
            {
                held.Add(source);
            }
            else
            {
                held.Remove(source);
            }
            var after = held.Count > 0;
            var press = !before && after;
            if (press && open)
            {
                pressedThisBox = true;
            }
            if (holding && said && now - saidAt >= seconds * 1000L)
            {
                note = Release("timeout");
                // Only a press already held: a fresh one on this read is the next press, let through.
                keepUntilLetGo = after && !press;
            }
            else if (holding && (!open || excluded()))
            {
                note = Release(open ? "excluded" : "window-closed");
            }
            if (!after)
            {
                keepUntilLetGo = false;
            }
            // Another source holding the confirm through the gap (a mirrored pad, the keyboard) is kept too, so the
            // game sees the confirm go up whichever sources it merges.
            var gap = source == edgeSource ? SecondEdgeRead(confirmHeld, out edgeNote)
                : confirmHeld && edge == SecondEdge.Send;
            if (press && holding)
            {
                // The second press itself goes through, and again after a one-read gap (SecondEdgeRead): on a box whose
                // text is still filling in, the game takes one press to fill it and a second to advance (2026-12-04b
                // log: handed on at 125-156 ms, the box moved only on a third press; the cause is [NEEDS VERIFICATION]).
                note = Release("second-press", " passed=1");
                keepUntilLetGo = false;
                edge = SecondEdge.Gap;
                edgeSource = source;
                edgeBox = box;
            }
            else if (press && armed && open && !choice && !excluded())
            {
                holding = true;
                armed = false;
                said = false;
                waitedForVoice = false;
                heldAt = now;
                note = Line(string.Create(CultureInfo.InvariantCulture,
                    $"withheld source={(source == KeyboardSource ? "keys" : $"pad{source}")}"));
            }
            sayNote = holding && !said ? SayWhenTheVoiceEnds(playing, now) : null;
            keep = holding || keepUntilLetGo || gap;
        }
        Tell(note, null);
        Tell(edgeNote, null);
        Tell(sayNote, say);
        return keep;
    }

    // Under the lock, on a read of the source that made the second press: true to keep the confirm from the game on this
    // read (the gap). The next read hands it on again, a second press, unless the box moved on since: then the game
    // already took the first, so the confirm stays kept until let go. Let go before, there is nothing to send.
    private bool SecondEdgeRead(bool confirmHeld, out string? note)
    {
        note = null;
        if (edge == SecondEdge.None)
        {
            return false;
        }
        var moved = box != edgeBox || !open || choice || excluded();
        if (!confirmHeld)
        {
            edge = SecondEdge.None;
            return false;
        }
        if (edge == SecondEdge.Gap)
        {
            // Moved already: the game holds the confirm down from the first edge, so handing it on adds no press.
            edge = moved ? SecondEdge.None : SecondEdge.Send;
            return !moved;
        }
        edge = SecondEdge.None;
        if (moved)
        {
            keepUntilLetGo = true;
            note = Line("second edge skipped by=box-moved");
            return true;
        }
        note = Line("second edge sent");
        return false;
    }

    // Under the lock: the test line's log line once the box's voice has ended or the wait hit its cap, else null.
    private string? SayWhenTheVoiceEnds(bool playing, long now)
    {
        string by;
        if (!playing)
        {
            by = waitedForVoice ? "voice-end" : "no-voice";
        }
        else if (now - heldAt >= VoiceWaitCapMilliseconds)
        {
            by = "cap";
        }
        else
        {
            waitedForVoice = true;
            return null;
        }
        said = true;
        saidAt = now;
        return Line(string.Create(CultureInfo.InvariantCulture, $"said by={by} wait={now - heldAt}ms"));
    }

    // Under the lock: ends the hold and words its log line. A press still down stays kept until let go, so the game
    // never sees the withheld press go down late (a choice's option, the next line).
    private string Release(string by, string passed = "")
    {
        holding = false;
        keepUntilLetGo = held.Count > 0;
        return Line(string.Create(CultureInfo.InvariantCulture,
            $"released by={by} after={milliseconds() - heldAt}ms{passed}"));
    }

    // Under the lock: a log line with the box's state.
    private string Line(string what) => string.Create(CultureInfo.InvariantCulture,
        $"dialogue hold: {what} hold={seconds}s window=0x{window ?? 0:x} line={line ?? "-"} choice={(choice ? "yes" : "no")}");

    // Outside the lock: logs the note and, with one, does what follows it.
    private void Tell(string? note, Action? then)
    {
        if (note is not null)
        {
            log(note);
            then?.Invoke();
        }
    }
}
