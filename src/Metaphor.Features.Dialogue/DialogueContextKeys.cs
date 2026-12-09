using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The line the dialogue window shows, as the mod cleaned it: its speaker (empty when none) and its text
/// (#879). Recorded for every line, spoken or not, so the speaker and line keys work with the reader off. Safe from any
/// of the game's threads.</summary>
public sealed class ShownLine
{
    private readonly Lock gate = new();
    private (string Speaker, string Text)? current;

    /// <summary>The line on screen, or null before any line or once its window closed.</summary>
    public (string Speaker, string Text)? Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    /// <summary>Debug builds only (#1586): told each line's speaker. None when null.</summary>
    public TalkLog? Talk { get; init; }

    /// <summary>A line was shown, with its cleaned speaker (empty when none) and text.</summary>
    public void Record(string speaker, string text)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        ArgumentNullException.ThrowIfNull(text);
        lock (gate)
        {
            current = (speaker, text);
        }
        Talk?.Heard(speaker);
    }

    /// <summary>The window closed: no line is on screen.</summary>
    public void Clear()
    {
        lock (gate)
        {
            current = null;
        }
    }
}

/// <summary>Which keys and buttons the dialogue's context keys (#879) use. Keys are Windows virtual-key codes, buttons
/// bits of the game's pad mask as in <see cref="DialogueBindings"/>; 0 leaves one unbound.</summary>
/// <param name="StopKey">Stops the speech.</param>
/// <param name="SpeakerKey">Says who is speaking.</param>
/// <param name="LineKey">Says the line on screen, without its speaker.</param>
/// <param name="StopButtons">The stop key on the pad.</param>
/// <param name="SpeakerButtons">The speaker key on the pad.</param>
/// <param name="LineButtons">The line key on the pad.</param>
public sealed record DialogueKeyBindings(
    int StopKey, int SpeakerKey, int LineKey, int StopButtons, int SpeakerButtons, int LineButtons)
{
    /// <summary><c>P</c>, <c>O</c> and <c>U</c> (<c>VK_P</c> 0x50, <c>VK_O</c> 0x4F, <c>VK_U</c> 0x55), keys no other
    /// mod control uses in dialogue (the field's area and objective keys are P and O, in free roam only); that the game binds none of them in dialogue is <c>[NEEDS VERIFICATION]</c> (no source records
    /// its keyboard defaults). On the pad (#1787): LT and RT held, then D-pad Down to stop, Left for who and Up for the
    /// line (<c>0x0100</c>, <c>0x0200</c>, <c>0x0040</c>, <c>0x0080</c>, <c>0x0010</c>,
    /// docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95). In dialogue the game uses the face
    /// buttons and shoulders, and the mod <c>X</c>, <c>R3</c> and <c>LB</c> + <c>RB</c>, so a single button is out
    /// (ADR 0023); the triggers are the mod's settings and help layer, held back from the game while a chord forms (the
    /// menus' shoulder hold), and only the held chord's D-pad button is hidden, so the D-pad alone still reaches the game.
    /// </summary>
    public static DialogueKeyBindings Default { get; } = new(0x50, 0x4F, 0x55, Triggers | 0x0040, Triggers | 0x0080,
        Triggers | 0x0010);

    private const int Triggers = 0x0100 | 0x0200;

    /// <summary>The bindings the settings file's <c>keys.dialogue</c> object names (#661), each missing or unusable
    /// one the default.</summary>
    public static DialogueKeyBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("dialogue", "stopKey", Default.StopKey),
            settings.Binding("dialogue", "speakerKey", Default.SpeakerKey),
            settings.Binding("dialogue", "lineKey", Default.LineKey),
            settings.Binding("dialogue", "stopButtons", Default.StopButtons),
            settings.Binding("dialogue", "speakerButtons", Default.SpeakerButtons),
            settings.Binding("dialogue", "lineButtons", Default.LineButtons));
    }
}

/// <summary>The dialogue's context keys (#879, ADR 0023): stop the speech, say who is speaking, and say the line on
/// screen. They act only while the dialogue window holds a message, and are hidden from the game then; elsewhere they
/// do nothing and the game keeps them. Who and the line are said outside the reader switch, so they work with the reader
/// off. A press is an up-to-down edge on any pad or the keyboard, as for <see cref="DialogueControls"/>, and a key
/// already held when the window opens doesn't fire. The bindings are read on each input read (#661). Idea only from
/// Unseen Desire, a Persona 5 Royal accessibility mod (heavenay.com/unseenDesire); no code read (CREDITS.md).</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.DialogueKeys)]
public sealed class DialogueContextKeys : IWindowInputControls
{
    private readonly Lock gate = new();
    private readonly Func<DialogueKeyBindings> liveBindings;
    private readonly ShownLine line;
    private readonly IAnnouncer announcer;
    private readonly Action stop;
    private readonly KeyPress stopHeld = new();
    private readonly KeyPress speakerHeld = new();
    private readonly KeyPress lineHeld = new();
    private bool open;

    /// <param name="bindings">The bindings in force, read on each input read.</param>
    /// <param name="line">The line on screen.</param>
    /// <param name="announcer">Where who and the line are said, reader on or off.</param>
    /// <param name="stop">Stops all speech.</param>
    public DialogueContextKeys(
        Func<DialogueKeyBindings> bindings, ShownLine line, IAnnouncer announcer, Action stop)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(stop);
        liveBindings = bindings;
        this.line = line;
        this.announcer = announcer;
        this.stop = stop;
    }

    /// <summary>One read of the message the dialogue window holds, as <see cref="DialogueControls.WindowRead"/>: a
    /// close leaves no line on screen.</summary>
    public void WindowRead(long? currentMessage)
    {
        var nowOpen = currentMessage is { } message && message != 0;
        lock (gate)
        {
            if (open && !nowOpen)
            {
                line.Clear();
            }
            open = nowOpen;
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var bindings = liveBindings();
        var stopNow = stopHeld.Holds(buttons, bindings.StopButtons);
        var speakerNow = speakerHeld.Holds(buttons, bindings.SpeakerButtons);
        var lineNow = lineHeld.Holds(buttons, bindings.LineButtons);
        var hidden = Read(pad, stopNow, speakerNow, lineNow);
        // Only a chord held is hidden (#1787), so a D-pad button alone still reaches the game (a reply choice has a
        // cursor, docs/raw-sources/select-window-reply-choice-2026-11-20.md; that the D-pad moves it is
        // [NEEDS VERIFICATION]); and not the triggers, held back
        // while the chord forms, so the game never sees one let go.
        var held = (stopNow ? bindings.StopButtons : 0) | (speakerNow ? bindings.SpeakerButtons : 0) |
            (lineNow ? bindings.LineButtons : 0);
        return hidden ? buttons & ~(held & ~ShoulderTaps.Triggers) : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var bindings = liveBindings();
        var stopNow = stopHeld.Holds(keys, bindings.StopKey);
        var speakerNow = speakerHeld.Holds(keys, bindings.SpeakerKey);
        var lineNow = lineHeld.Holds(keys, bindings.LineKey);
        var hidden = Read(KeyPress.KeyboardSource, stopNow, speakerNow, lineNow);
        return hidden && (stopNow || speakerNow || lineNow)
            ? [.. keys.Where(key => key != bindings.StopKey && key != bindings.SpeakerKey && key != bindings.LineKey)]
            : keys;
    }

    /// <summary>Records what <paramref name="source"/> holds, acts on each press, and says whether the bindings are
    /// hidden from the game: while the window is open.</summary>
    private bool Read(int source, bool stopNow, bool speakerNow, bool lineNow)
    {
        bool stopPressed;
        bool speakerPressed;
        bool linePressed;
        bool inDialogue;
        lock (gate)
        {
            inDialogue = open;
            stopPressed = stopHeld.Update(source, stopNow) && open;
            speakerPressed = speakerHeld.Update(source, speakerNow) && open;
            linePressed = lineHeld.Update(source, lineNow) && open;
        }
        // Outside the lock: the announcer may take its time.
        if (stopPressed)
        {
            stop();
        }
        if (speakerPressed || linePressed)
        {
            var shown = line.Current;
            if (speakerPressed)
            {
                Say(shown is not { } who ? "No line on screen" : who.Speaker.Length == 0 ? "No speaker" : who.Speaker);
            }
            if (linePressed)
            {
                Say(shown is { } on ? on.Text : "No line on screen");
            }
        }
        return inDialogue;
    }

    private void Say(string text) => announcer.Announce(new Announcement(text, Interrupt: true));
}
