using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Which buttons and keys the dialogue controls (#58) use. Buttons are bits of the game's own 16-bit pad mask
/// and a binding of several bits means all of them held together; keys are Windows virtual-key codes.</summary>
/// <param name="RepeatButtons">The buttons that repeat the last dialogue line.</param>
/// <param name="ReaderButtons">The buttons that turn the dialogue reader on or off.</param>
/// <param name="RepeatKey">The key that repeats the last dialogue line.</param>
/// <param name="ReaderKey">The key that turns the dialogue reader on or off.</param>
public sealed record DialogueBindings(int RepeatButtons, int ReaderButtons, int RepeatKey, int ReaderKey)
{
    /// <summary>X and LB + RB, R and T (#58's design comment). The game's mask puts XInput's X at <c>0x8000</c>, LB at
    /// <c>0x400</c> and RB at <c>0x800</c> on game build 548ddc95… (Steam build 18330018):
    /// docs/raw-sources/pad-and-keyboard-state-2026-11-16.md. R and T are <c>VK_R</c> (0x52) and <c>VK_T</c> (0x54).
    /// The settings file can rebind each (#661, <see cref="From"/>). The reader binding is
    /// <see cref="ReaderBinding"/>'s, which the menus share.</summary>
    public static DialogueBindings Default { get; } =
        new(0x8000, ReaderBinding.Default.Buttons, 0x52, ReaderBinding.Default.Key);

    /// <summary>The bindings the settings file's <c>keys.dialogue</c> object names (#661), each missing or unusable
    /// one the default.</summary>
    public static DialogueBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var reader = ReaderBinding.From(settings);
        return new(
            settings.Binding("dialogue", "repeatButtons", Default.RepeatButtons),
            reader.Buttons,
            settings.Binding("dialogue", "repeatKey", Default.RepeatKey),
            reader.Key);
    }
}

/// <summary>The dialogue controls (#58): the repeat binding re-speaks the last line in full and the reader binding turns
/// spoken dialogue on or off. They act only while the last <see cref="WindowRead"/> found the dialogue window holding a
/// message, and are hidden from the game then. While it's closed, before any read, or when it couldn't be read, they do
/// nothing and the game keeps them (#206, #232). A press is an up-to-down edge of a binding held on any pad or the
/// keyboard, so a second pad mirroring the first (Steam Input's virtual pad) or one whose sticks drift can't fire it
/// again, and a binding already held when the window opens doesn't fire. The input frame (#301) hands it each pad and
/// keyboard read and each read of the window, from any of the game's threads. While a pop-up is on screen (a tutorial's
/// page, #118) the repeat binding re-speaks the pop-up instead, and acts and is hidden even with the dialogue window
/// closed. The reader binding also acts in the field (the window reads closed) and over a pop-up, handed to the game there (#769); menus take it before it gets here (InputFrame). The bindings are read on each input read, so a rebinding in
/// the settings file applies at once (#661).</summary>
[FeatureSetting<DialogueFeature>(
    DialogueFeature.Dialogue, DialogueFeature.WindowCloseStop, DialogueFeature.RepeatLoot, DialogueFeature.RepeatRow)]
public sealed class DialogueControls : IWindowInputControls, IKeyConfigPadControls
{
    private readonly Lock gate = new();
    private readonly Func<DialogueBindings> liveBindings;
    private readonly DialogueHistory history;
    private readonly IReaderSwitch reader;
    private readonly IAnnouncer announcer;
    private readonly Action? onClose;
    private readonly SpeechSource? windowSpeech;
    private readonly Func<bool>? stopOn;
    private readonly Func<string?>? onScreen;
    // A zero slot in the key list holds an unbound key, as these have always read it (#722).
    private readonly KeyPress repeat = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress toggle = new() { ZeroSlotHoldsUnboundKey = true };
    private bool open;
    // The last read of the window found it readable, open or closed: the field is the closed case (#769).
    private bool readable;
    // The history's count when the window last closed: repeat speaks only lines recorded after it (#526).
    private long closedAt;

    /// <param name="bindings">The buttons and keys.</param>
    /// <param name="history">The lines spoken, for repeat.</param>
    /// <param name="reader">The switch the reader binding toggles.</param>
    /// <param name="announcer">Where repeat speaks, reader on or off.</param>
    /// <param name="onClose">Told when the dialogue window closes.</param>
    /// <param name="windowSpeech">The window's speech, stopped when the window closes (#676); its lines and the repeat
    /// go through it.</param>
    /// <param name="stopOn">Whether a closed window stops its line (<see cref="DialogueFeature.WindowCloseStop"/>); null is
    /// yes.</param>
    /// <param name="onScreen">What the pop-up on screen last said, or null while none is up; asked on each read, so it
    /// must be cheap.</param>
    public DialogueControls(
        DialogueBindings bindings,
        DialogueHistory history,
        IReaderSwitch reader,
        IAnnouncer announcer,
        Action? onClose = null,
        SpeechSource? windowSpeech = null,
        Func<string?>? onScreen = null,
        Func<bool>? stopOn = null)
        : this(() => bindings, history, reader, announcer, onClose, windowSpeech, onScreen, stopOn)
    {
        ArgumentNullException.ThrowIfNull(bindings);
    }

    /// <summary>Dialogue controls on the bindings in force, read on each input read (#661).</summary>
    public DialogueControls(
        Func<DialogueBindings> bindings,
        DialogueHistory history,
        IReaderSwitch reader,
        IAnnouncer announcer,
        Action? onClose = null,
        SpeechSource? windowSpeech = null,
        Func<string?>? onScreen = null,
        Func<bool>? stopOn = null)
    {
        this.onClose = onClose;
        this.windowSpeech = windowSpeech;
        this.stopOn = stopOn;
        this.onScreen = onScreen;
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(announcer);
        liveBindings = bindings;
        this.history = history;
        this.reader = reader;
        this.announcer = announcer;
    }

    /// <summary>What the repeat binding says when no dialogue or pop-up is up and the game keeps the binding (#1305): the
    /// loot screen's description, else a menu's focused row. Asked on each read, so it must be cheap. It never hides the
    /// binding from the game: nothing here says the game has no use for it on that screen.</summary>
    public Func<string?>? Lingering { get; init; }

    /// <summary>Whether a press of the repeat binding is the game's own action on the menu screen shown (#1761): no
    /// lingering line answers it then. Asked only when a held binding has a lingering line to say; null, never.</summary>
    public Func<RepeatPress, bool>? TakenByGame { get; init; }

    /// <summary>The lingering lines in order of priority: the first one that has something to say.</summary>
    public static Func<string?> LingeringOf(params Func<string?>[] sources) =>
        () =>
        {
            foreach (var source in sources)
            {
                if (source() is { } line)
                {
                    return line;
                }
            }
            return null;
        };

    /// <summary><paramref name="lingering"/> only while a menu or window is open (#1760): in free roam the repeat binding
    /// is the melee attack, so it says nothing and <paramref name="forget"/> ends what the closed screens kept. With no
    /// free-roam read (<paramref name="inFreeRoam"/> null), <paramref name="lingering"/> unchanged. That the loot window
    /// and every menu read as not free roam (<c>IFieldReads.InFreeRoam</c>: no menu open, no message window, idle scene)
    /// is <c>[NEEDS VERIFICATION]</c> by ear on build 548ddc95.</summary>
    public static Func<string?> LingeringOffFreeRoam(Func<bool>? inFreeRoam, Action forget, Func<string?> lingering)
    {
        ArgumentNullException.ThrowIfNull(forget);
        ArgumentNullException.ThrowIfNull(lingering);
        if (inFreeRoam is null)
        {
            return lingering;
        }
        return () =>
        {
            if (!inFreeRoam())
            {
                return lingering();
            }
            forget();
            return null;
        };
    }

    /// <summary>What the repeat binding says over the dialogue: the pop-up on screen, else the battle results line
    /// (#1092); null when neither is provided.</summary>
    public static Func<string?>? OnScreen(PopupOnScreen? popup, BattleResultsOnScreen? results) =>
        popup is null && results is null ? null : () => popup?.Said ?? results?.Said;

    /// <summary>One read of the message the dialogue window holds (<c>[W+0x60]</c>): non-zero while a line or a choice
    /// is on screen, 0 once the window closes, and null when it couldn't be read, which counts as closed. Game build
    /// 548ddc95… (Steam build 18330018): docs/raw-sources/dialogue-window-flag-session5-2026-11-17.md. A close makes
    /// every line so far stale, so repeat in the next window never replays the last window's line (#526).</summary>
    public void WindowRead(long? currentMessage)
    {
        var nowOpen = currentMessage is { } message && message != 0;
        bool closed;
        lock (gate)
        {
            closed = open && !nowOpen;
            if (closed)
            {
                closedAt = history.Recorded;
                // A closed window ends the conversation: the next line says its speaker again (#539).
                onClose?.Invoke();
            }
            open = nowOpen;
            readable = currentMessage is not null;
        }
        // Outside the lock, as speech is (#676): a read that finds the window open marks its line as on screen, and the
        // close stops that line if it's still the last thing said.
        if (nowOpen)
        {
            windowSpeech?.Shown();
        }
        else if (closed)
        {
            if (stopOn?.Invoke() ?? true)
            {
                windowSpeech?.StopSpeaking();
            }
        }
    }

    /// <summary>Takes one read of <paramref name="pad"/>'s buttons, acts on a press, and returns the buttons to hand
    /// the game: without the bound ones while the window is open.</summary>
    public int Pad(int pad, int buttons) => Pad(pad, buttons, made: true);

    /// <summary>Takes one read of <paramref name="pad"/>'s buttons that the game reports as made or not (#225). A read
    /// not made is ignored, so leftover bits in it can't fire a binding, and its buttons are handed back
    /// unchanged.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var bindings = liveBindings();
        var repeatHeld = repeat.Holds(buttons, bindings.RepeatButtons);
        var toggleHeld = toggle.Holds(buttons, bindings.ReaderButtons);
        var (repeatHidden, toggleHidden) = Read(pad, bindings.RepeatButtons, repeatHeld, toggleHeld);
        return buttons & ~((repeatHidden ? bindings.RepeatButtons : 0) | (toggleHidden ? bindings.ReaderButtons : 0));
    }

    /// <summary>Hears one read of <paramref name="pad"/>'s buttons on Key Configuration (#1756), where the game gets every
    /// button as read: only the repeat binding acts, with a lingering line (the focused row; silent while the page
    /// waits for a key, which the press is the binding of). Nothing is held back.</summary>
    public void KeyConfigPad(int pad, int buttons)
    {
        var binding = liveBindings().RepeatButtons;
        Read(pad, binding, repeat.Holds(buttons, binding), toggleHeld: false);
    }

    /// <summary>Takes one read of the keys held down, acts on a press, and returns the keys to hand the game: without the
    /// bound ones while the window is open.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var bindings = liveBindings();
        var (repeatHidden, toggleHidden) = Read(
            KeyPress.KeyboardSource, bindings.RepeatKey,
            repeat.Holds(keys, bindings.RepeatKey), toggle.Holds(keys, bindings.ReaderKey));
        return repeatHidden || toggleHidden
            ? [.. keys.Where(key => !(repeatHidden && key == bindings.RepeatKey) && !(toggleHidden && key == bindings.ReaderKey))]
            : keys;
    }

    /// <summary>Records what <paramref name="source"/> holds, acts on each press, and says whether each binding is
    /// hidden from the game.</summary>
    private (bool Repeat, bool Toggle) Read(int source, int repeatBinding, bool repeatHeld, bool toggleHeld)
    {
        // Asked outside the lock: it takes the pop-ups' own.
        var popUp = onScreen?.Invoke();
        var lingering = popUp is null ? Lingering?.Invoke() : null;
        if (repeatHeld && lingering is not null
            && TakenByGame?.Invoke(new RepeatPress(source == KeyPress.KeyboardSource, repeatBinding)) == true)
        {
            lingering = null;
        }
        bool repeatPressed;
        bool togglePressed;
        bool repeating;
        bool inDialogue;
        long since;
        lock (gate)
        {
            inDialogue = open;
            repeating = open || popUp is not null;
            since = closedAt;
            // A lingering line is said only when nothing hides the binding; the dialogue's own line wins while it's open.
            repeatPressed = repeat.Update(source, repeatHeld) && (repeating || lingering is not null);
            lingering = open ? null : lingering;
            togglePressed = toggle.Update(source, toggleHeld) && (open || readable || popUp is not null);
        }
        // Spoken outside the lock: the announcer may take its time.
        if (repeatPressed)
        {
            announcer.Announce(new Announcement(
                popUp ?? lingering ?? history.LatestSince(since) ?? "No dialogue to repeat", Interrupt: true)
            {
                Kind = SpeechKind.Key,
            });
        }
        if (togglePressed)
        {
            reader.Toggle();
        }
        return (repeating, inDialogue);
    }
}
