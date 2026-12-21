using Metaphor.Core.Menus;
using Metaphor.Core.Recording;

namespace Metaphor.Core.Input;

/// <summary>What the frame hands the game for one pad read, and the window read it was decided on.</summary>
public readonly record struct PadAnswer(int Buttons, long? Window);

/// <summary>What the frame hands the game for one keyboard read, and the window read it was decided on.
/// <paramref name="Blocked"/> says every key is kept from the game (#754), the fixed keys too (Escape, the arrows,
/// Enter: the mask the game keeps beside its key list, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
/// <paramref name="Enter"/> says this read hands the game an Enter for the player's A on name entry (#1106,
/// <see cref="NameEntryEnter"/>): its code is in <paramref name="Keys"/>, and the hook sets its mask bit too.</summary>
public readonly record struct KeysAnswer(IReadOnlyList<int> Keys, long? Window, bool Blocked = false, bool Enter = false);

/// <summary>The per-frame input rules (#301), behind the pad and keyboard hooks: on each read it hands the dialogue
/// controls a read of the window and the menu screens a read of whether the menus are open, then the read to the menu
/// controls first and what they leave to the dialogue controls, so in a menu the reader binding toggles once, through
/// them. A pad read the game reports as not made (#225) fires nothing and comes back unchanged. The answer only ever
/// clears bits or drops keys from the read, so the hook's write-back can't add input the game didn't see, with three
/// exceptions: the shoulder taps (#811, <see cref="ShoulderTaps"/>), applied after every control, hand on a tap of LB or
/// RB for a few reads after the player let go of it, a press the game held back but did see; and the one translated
/// press of ADR 0028 (#1106, <see cref="NameEntryEnter"/>): the player's A on name entry hands the next keyboard reads
/// one Enter press, held over several reads; and the keys a control sends (#1502, <see cref="IKeySender"/>), such as
/// auto-walk's movement keys with no controller, added to a made keyboard read. The sticks are their own
/// answer (<see cref="Sticks"/>): a control may hand the game a stick at rest, or the left stick pushed for auto-walk
/// (#184), and never a button. It keeps no state of its
/// own; the controls and the taps lock theirs, so any of the game's threads may call it.</summary>
public sealed class InputFrame
{
    private readonly IGameInputState game;
    private readonly MenuScreens screens;
    private readonly IInputControls[] controls;
    private readonly IWindowInputControls[] windowControls;
    private readonly IKeyConfigPadControls[] keyConfigControls;
    private readonly IStickControls[] stickControls;
    private readonly IMouseControls[] mouseControls;
    private readonly IKeySender[] senders;
    private readonly IKeyWatcher? watcher;
    private readonly IPadWatcher? padWatcher;
    private readonly LastInputDevice? lastDevice;
    private readonly Func<bool>? typing;
    private readonly ShoulderTaps? taps;
    private readonly IInputBlock? block;
    private readonly NameEntryEnter? enter;

    public InputFrame(IGameInputState game, MenuScreens screens, IInputControls menus, IWindowInputControls dialogue)
        : this(game, screens, menus, dialogue, NoControls)
    {
    }

    /// <summary>Controls that hand every read on unchanged, for a frame without field controls.</summary>
    public static IInputControls NoControls => PassThrough.Instance;

    /// <summary>A frame whose <paramref name="field"/> controls (#181) get what the dialogue controls leave;
    /// <paramref name="watcher"/>, when given, sees each keyboard read first, as the game read it, and changes
    /// nothing; <paramref name="padWatcher"/>, when given, sees each pad read the same way. <paramref name="report"/>,
    /// when given, takes each read before the menu controls: the mark key (#597), which works on every screen.</summary>
    public InputFrame(
        IGameInputState game, MenuScreens screens, IInputControls menus, IWindowInputControls dialogue,
        IInputControls field, IKeyWatcher? watcher = null, IPadWatcher? padWatcher = null,
        IInputControls? report = null, LastInputDevice? lastDevice = null)
        : this(game, screens, Ordered(report ?? NoControls, menus, dialogue, field), watcher, padWatcher, lastDevice)
    {
    }

    /// <summary>A frame whose <paramref name="controls"/> take each read in their order, each handed what the one
    /// before left (#784, the feature modules' order); those that take window reads get each one first. The watchers
    /// are as above. While <paramref name="typing"/> says the game takes typed text (the name entry screen), the keys
    /// that type a character reach no control and always reach the game, so a name with a T in it doesn't turn the
    /// reader off (#807); other keys, such as F8, go to the controls as usual. <paramref name="taps"/>, when given, takes
    /// each pad read after the controls: they see a held shoulder, the game a tap of it on release (#811), and once it
    /// is handed to the game as a hold the controls stop seeing it (#835). While <paramref name="block"/> says so, the
    /// game gets nothing from a read, after the controls have taken it (#754). <paramref name="enter"/>, when given,
    /// hears each pad read as the game gets it and may hand the keyboard reads one Enter press (#1106); never while the
    /// block keeps either read.</summary>
    public InputFrame(
        IGameInputState game, MenuScreens screens, IReadOnlyList<IInputControls> controls, IKeyWatcher? watcher,
        IPadWatcher? padWatcher, LastInputDevice? lastDevice, Func<bool>? typing = null, ShoulderTaps? taps = null,
        IInputBlock? block = null, NameEntryEnter? enter = null)
    {
        this.enter = enter;
        this.typing = typing;
        this.taps = taps;
        this.block = block;
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(controls);
        this.game = game;
        this.screens = screens;
        this.controls = [.. controls];
        windowControls = [.. this.controls.OfType<IWindowInputControls>()];
        keyConfigControls = [.. this.controls.OfType<IKeyConfigPadControls>()];
        stickControls = [.. this.controls.OfType<IStickControls>()];
        mouseControls = [.. this.controls.OfType<IMouseControls>()];
        senders = [.. this.controls.OfType<IKeySender>()];
        this.watcher = watcher;
        this.padWatcher = padWatcher;
        this.lastDevice = lastDevice;
    }

    /// <summary>Where each read is recorded as it arrives, before any control takes it (#1872): dev mode's recorder,
    /// or none.</summary>
    public IRecorder Recorder { get; init; } = NoRecorder.Instance;

    // While a name is typed, the keys and the pad that type it are the player's name (#585): never recorded, so a replay
    // stops there.
    private void Record(string name, params object?[] args)
    {
        if (typing?.Invoke() == true && name != "WindowMessage")
        {
            Recorder.Add(RecordKind.Unrecordable, name, null, null);
        }
        else
        {
            Recorder.Add(RecordKind.Input, name, RecordJson.Args(args), null);
        }
    }

    /// <summary>Takes one read of <paramref name="pad"/>'s 16-bit <paramref name="buttons"/>, made or not, and returns
    /// the buttons to hand the game: a subset of them, but for a shoulder tap being replayed (#811).</summary>
    public PadAnswer Pad(int pad, int buttons, bool made)
    {
        if (Recorder.IsOn)
        {
            Record("Pad", pad, buttons, made);
        }
        var window = ReadState();
        padWatcher?.Pad(pad, buttons, made);
        lastDevice?.Pad(buttons);
        if (made && block?.BlocksPad != true && CursorScreens.IdOf(screens.CurrentClass) == CursorScreenId.KeyConfig)
        {
            // Key Configuration (#1324, evidence: the 2026-12-01d log on the issue, R3 read 0x0004, handed 0x0000): the game waits for a button to assign, so no control takes the read and the
            // game gets every button as read (R3, the settings and help chords, the mark key, the shoulders). The
            // "waiting" state isn't reliably readable (SettingsPages.KeyConfigStateOffset), so it is the whole screen.
            // Those that only listen (the repeat binding, #1756) still hear it, and cannot change what the game gets.
            foreach (var listener in keyConfigControls)
            {
                listener.KeyConfigPad(pad, buttons);
            }
            return new(buttons, window);
        }
        var shoulders = taps?.Read(pad, buttons, made) ?? ShoulderRead.None;
        var handed = buttons;
        foreach (var control in controls)
        {
            handed = control.Pad(pad, handed, made);
        }
        handed &= buttons;
        if (made && block?.BlocksPad == true)
        {
            // A shoulder or trigger held now was pressed for the mod: let go after the block ends, it is no tap for the
            // game (#2074).
            taps?.Chord(pad);
            enter?.Pad(pad, buttons, made, kept: true);
            return new(0, window);
        }
        // What the game gets: an A a control kept for the mod is no press of the game's.
        enter?.Pad(pad, handed, made);
        return new(shoulders.Game(handed), window);
    }

    /// <summary>Takes one read of <paramref name="pad"/>'s <paramref name="sticks"/>, after <see cref="Pad"/> took its
    /// <paramref name="buttons"/> (as the game read them), and returns the sticks to hand the game (#701, #184): each
    /// control that takes sticks (<see cref="IStickControls"/>) gets them in the controls' order, handed what the one
    /// before left. A stick a control changed while a shoulder is held back makes that hold a chord, so the shoulder
    /// isn't tapped to the game on release (<see cref="ShoulderTaps.Chord"/>). A read the game reports as not made comes
    /// back as the game read it, so nothing is added to it. While the block keeps the pad from the game (#754), the
    /// controls and the game get both sticks at rest (#1483): the character walked with F2 open in the field while the
    /// pad's buttons were kept, so the stick is the likely way in (that the field reads it from this state is
    /// [NEEDS VERIFICATION], docs/findings/pad-sticks-in-pad-state-static.md), and a control such as the blocked bump
    /// must not hear a push the game never gets.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks, bool made)
    {
        if (Recorder.IsOn)
        {
            Record("Sticks", pad, buttons, sticks, made);
        }
        if (!made)
        {
            return sticks;
        }
        var blocked = block?.BlocksPad == true;
        var handed = blocked ? PadSticks.Rest : sticks;
        foreach (var control in stickControls)
        {
            handed = control.Sticks(pad, buttons, handed);
        }
        if (blocked)
        {
            return PadSticks.Rest;
        }
        if (handed != sticks)
        {
            taps?.Chord(pad);
        }
        return handed;
    }

    /// <summary>Takes one read of the keys held down and returns the keys to hand the game: <paramref name="keys"/>
    /// itself when none is dropped, or the ones kept, in their order. A read the game reports as not
    /// <paramref name="made"/> (it cleared the state) gets no Enter for an A on name entry (#1106), and ends one held.
    /// A made read gets the keys the senders send (#1502) after the ones kept, none twice and none past the game's six
    /// slots; never while the block keeps the keys.</summary>
    public KeysAnswer Keys(IReadOnlyList<int> keys, bool made = true)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (Recorder.IsOn)
        {
            Record("Keys", keys, made);
        }
        var window = ReadState();
        // A watcher speaks for the game's screen (the name entry's Enter hint), so while the block already keeps the
        // keys from the game it hears none of them either (#1086).
        if (block?.BlocksKeys != true)
        {
            watcher?.Keys(keys);
        }
        lastDevice?.Keys(keys);
        // A Ctrl chord isn't typing (#585's Ctrl+R, a saved letter key): with Ctrl held the letters reach the controls, and the game gets
        // only what they hand on.
        var typed = typing?.Invoke() == true && !keys.Any(IsControl);
        var handed = typed && keys.Any(TypesACharacter)
            ? keys.Where(key => !TypesACharacter(key)).ToList()
            : keys;
        if (!made)
        {
            block?.KeysUnread();
        }
        foreach (var control in controls)
        {
            handed = control.Keys(handed);
        }
        // Taken even while blocked, so a press made before the block can't come out after it, nor a hold go on past it.
        var addEnter = enter?.TakeEnter(reach: made && block?.BlocksKeys != true) == true;
        if (block?.BlocksKeys == true)
        {
            return new([], window, Blocked: true);
        }
        var kept = made ? WithSent(Kept(keys, handed, typed), keys) : Kept(keys, handed, typed);
        return addEnter ? new(WithEnter(kept), window, Enter: true) : new(kept, window);
    }

    // Windows' virtual-key code for Enter, which the game's key list holds while it is down
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int EnterCode = 0x0D;

    // The keys handed on plus each one a sender sends for this read of the player's held keys, while a slot is free.
    private IReadOnlyList<int> WithSent(IReadOnlyList<int> kept, IReadOnlyList<int> held)
    {
        List<int>? with = null;
        foreach (var sender in senders)
        {
            foreach (var key in sender.Sent(held))
            {
                with ??= [.. kept];
                if (key > 0 && with.Count < GameKeyList.Slots && !with.Contains(key))
                {
                    with.Add(key);
                }
            }
        }
        return with is null || with.Count == kept.Count ? kept : with;
    }

    // The keys handed on plus Enter's code, unless it is there already or the list is full; the mask bit still says it.
    private static IReadOnlyList<int> WithEnter(IReadOnlyList<int> keys) =>
        keys.Contains(EnterCode) || keys.Count >= GameKeyList.Slots ? keys : [.. keys, EnterCode];

    /// <summary>Takes one message to the game's window and says whether the game gets it (#1086): typed text reaches
    /// the game as character messages, not through the keyboard read (docs/findings/window-proc-typed-text.md), so
    /// while the block keeps the keys a character message is kept too. Only the message's low 32 bits are its code. A
    /// mouse button going down (<see cref="MouseButtons.Down"/>) is handed to the controls that take one
    /// (<see cref="IMouseControls"/>, #1154) and reaches the game unless the block keeps the mouse
    /// (<see cref="IInputBlock.BlocksMouse"/>, #2160: a click resumed a held movie); a button going up always does, so
    /// a press made before the block is let go.</summary>
    public bool PassesWindowMessage(long message)
    {
        var code = (uint)(message & 0xFFFF_FFFF);
        // The code only: the message's upper bits may carry a typed character (#1872's privacy, ADR 0035).
        if (Recorder.IsOn)
        {
            Record("WindowMessage", (long)code);
        }
        if (code == FocusLost)
        {
            block?.WindowLeft();
            return true;
        }
        if (MouseButtons.Down(code) is { } button)
        {
            foreach (var control in mouseControls)
            {
                control.MouseDown(button);
            }
        }
        if (MouseButtons.IsPress(code))
        {
            return block?.BlocksMouse != true;
        }
        // The message first: it is cheap, and the block may take a lock, which no other message should wait on.
        return !CarriesACharacter(code) || block?.BlocksKeys != true;
    }

    // WM_KILLFOCUS (WinUser.h, Windows SDK): sent to the window that had the keyboard focus as it loses it
    // (https://learn.microsoft.com/windows/win32/inputdev/wm-killfocus).
    private const uint FocusLost = 0x0008;

    // WM_CHAR, WM_DEADCHAR, WM_SYSCHAR, WM_SYSDEADCHAR, WM_UNICHAR and WM_IME_CHAR (WinUser.h, Windows SDK).
    private static bool CarriesACharacter(uint message) => message is 0x102 or 0x103 or 0x106 or 0x107 or 0x109 or 0x286;

    // Either Ctrl's virtual-key code: the game's key list holds the left and right ones (0xA2, 0xA3) and skips 0x11
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95).
    private static bool IsControl(int key) => key is 0x11 or 0xA2 or 0xA3;

    /// <summary>Whether a key types in a name: the letters, the digits, the punctuation and Backspace (name entry takes
    /// each as a character message, docs/findings/name-entry-enter-is-a-window-character.md, so keeping the key from the
    /// keyboard read would not stop it typing). F1 to F12 and Delete don't.</summary>
    public static bool TypesACharacter(int key) =>
        key is 0x08 or (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0xBA and <= 0xC0) or (>= 0xDB and <= 0xDE);

    private static IInputControls[] Ordered(
        IInputControls report, IInputControls menus, IWindowInputControls dialogue, IInputControls field)
    {
        ArgumentNullException.ThrowIfNull(menus);
        ArgumentNullException.ThrowIfNull(dialogue);
        ArgumentNullException.ThrowIfNull(field);
        return [report, menus, dialogue, field];
    }

    /// <summary>Controls that hand every read on unchanged, for a frame without field controls.</summary>
    private sealed class PassThrough : IInputControls
    {
        public static PassThrough Instance { get; } = new();

        public int Pad(int pad, int buttons, bool made) => buttons;

        public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;
    }

    private long? ReadState()
    {
        var window = game.DialogueWindow();
        foreach (var control in windowControls)
        {
            control.WindowRead(window);
        }
        screens.MenusRead(game.MenusOpen());
        return window;
    }

    // While text is typed, the character keys were kept from the controls, so are kept for the game.
    private static IReadOnlyList<int> Kept(IReadOnlyList<int> keys, IReadOnlyList<int> handed, bool typed)
    {
        if (ReferenceEquals(keys, handed))
        {
            return keys;
        }
        var kept = keys.Where(key => (typed && TypesACharacter(key)) || handed.Contains(key)).ToList();
        return kept.Count == keys.Count ? keys : kept;
    }
}
