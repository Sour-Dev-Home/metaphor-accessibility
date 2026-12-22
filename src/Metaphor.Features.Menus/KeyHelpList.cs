using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the key list was opened over (#2074); it closes when any of it changes.</summary>
/// <param name="Where">Where the player is, as the help key tells it.</param>
/// <param name="Screen">The menu screen's class, or null for none.</param>
/// <param name="InControl">Whether the player has the controls in the field: losing them is a change, getting them back
/// is not, as just after arriving on a map.</param>
/// <param name="Map">The map, or null when it can't be read, which is no change.</param>
/// <param name="TimedRun">Whether the game's timed run is on, where the list never opens.</param>
public sealed record KeyListMoment(KeyPlaces Where, string? Screen, bool InControl, int? Map, bool TimedRun)
{
    /// <summary>Whether a list opened over this may stay open over <paramref name="now"/>.</summary>
    public bool Holds(KeyListMoment now)
    {
        ArgumentNullException.ThrowIfNull(now);
        return !now.TimedRun && Where == now.Where && Screen == now.Screen && (!InControl || now.InControl) &&
            (Map is null || now.Map is null || Map == now.Map);
    }
}

/// <summary>The help key as a list to step through (#2074, the maintainer's decision of 2026-12-16): F1, or the settings
/// menu's chord with Y, opens it and says the first action that works here; Up and Down move one action at a time,
/// round the ends; the player's own cancel button, Escape, or the same key or chord closes it. While it is open the game
/// gets nothing (<see cref="IInputBlock"/>, as the settings menu's), and every key and button held as it closes stays
/// kept until let go (<see cref="HeldInput"/>). It closes by itself, and says so, once what it was opened over changes
/// (<see cref="KeyListMoment"/>: a battle, a scene, a map, a screen), the game's window loses the focus, the pad that
/// drives it goes away, or anything in it fails. In the game's timed run it doesn't open, and the read goes on to the
/// help key, which says its one line and keeps nothing else (<see cref="KeyHelp"/>). Nothing in it pauses the game. Safe
/// to call from any of the game's threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.KeyHelpList)]
[SuppressMessage("Design", "CA1031", Justification = "Whatever fails in the list, the game's controls must come back.")]
public sealed class KeyHelpList : IInputControls, IInputBlock
{
    /// <summary>Said as it closes, by the player or by itself.</summary>
    public const string ClosedText = "Key list closed.";

    // Codes as SettingsMenu cites them (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95).
    private const int Escape = 0x1B;
    private const int Up = 0x26;
    private const int Down = 0x28;
    private const int PadUp = 0x0010;
    private const int PadDown = 0x0040;
    private const int PadB = 0x2000;

    private readonly Lock gate = new();
    private readonly Func<InputDevice, KeyListPage> pages;
    private readonly Func<KeyListMoment> moment;
    private readonly IAnnouncer speech;
    private readonly Func<SettingsMenuBindings> bindings;
    private readonly Func<bool> on;
    private readonly HeldInput held = new();
    private KeyListPage page = new("", []);
    private KeyListMoment? over;
    private InputDevice device;
    private int? driver;
    private readonly HashSet<int> settled = [];
    private int index;
    private bool open;
    // Set by the window's thread, which never waits on the gate; taken by the next read.
    private volatile bool left;

    /// <param name="pages">The list for where the player is, in a device's names.</param>
    /// <param name="moment">What it is opened over, read at the opening and on each read while open.</param>
    /// <param name="speech">Where it speaks: straight to speech, not the reader switch, behind its setting.</param>
    /// <param name="bindings">The help key and chord, read on each read.</param>
    /// <param name="on">Whether it and the help key are on: off, it closes and hands every read on.</param>
    public KeyHelpList(
        Func<InputDevice, KeyListPage> pages, Func<KeyListMoment> moment, IAnnouncer speech,
        Func<SettingsMenuBindings> bindings, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(moment);
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(on);
        this.pages = pages;
        this.moment = moment;
        this.speech = speech;
        this.bindings = bindings;
        this.on = on;
    }

    /// <summary>The player's own cancel button; 0 when it has none, and then B closes the list.</summary>
    public Func<int> Cancel { get; init; } = () => PadB;

    /// <summary>The player's own chords for the help key (#1188), which close the list as its own chord does.</summary>
    public Func<IReadOnlyList<int>> OwnChords { get; init; } = () => [];

    /// <summary>The device the help key itself names on opening: the keyboard, or the controller when a chord came as
    /// the key.</summary>
    public Func<InputDevice> Device { get; init; } = () => InputDevice.Keyboard;

    /// <summary>The time in milliseconds, for how long a pad has gone unread.</summary>
    public required Func<long> MillisecondsNow { get; init; }

    /// <summary>Whether the "n of total" is said, asked with whether this is a first focus.</summary>
    public Func<bool, bool> Positions { get; init; } = _ => true;

    /// <summary>Called after the opening line is said, with the device it names: the first-time tip for its keys.</summary>
    public Action<InputDevice> Opened { get; init; } = _ => { };

    /// <summary>Told the kind of failure that closed it, for a log.</summary>
    public Action<string> Failed { get; init; } = _ => { };

    /// <summary><see cref="IsOpen"/> without its lock, which is held while it speaks: for a tip held back
    /// (<see cref="Metaphor.Core.Announcements.TipLine.Fits"/>).</summary>
    internal bool OpenNow => Volatile.Read(ref open);

    /// <summary>Whether the list is open.</summary>
    public bool IsOpen
    {
        get
        {
            lock (gate)
            {
                return IsOn() && open;
            }
        }
    }

    public bool BlocksPad
    {
        get
        {
            lock (gate)
            {
                return IsOn() && (open || held.KeepsPad);
            }
        }
    }

    public bool BlocksKeys
    {
        get
        {
            lock (gate)
            {
                return IsOn() && (open || held.KeepsKeys);
            }
        }
    }

    /// <summary>The game's window lost the focus: the next read closes the list.</summary>
    public void WindowLeft() => left = true;

    public void KeysUnread()
    {
        lock (gate)
        {
            held.KeysUnread();
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        lock (gate)
        {
            if (!made)
            {
                // Gone, not the game's own short gap between reads (HeldInput.Unread).
                if (held.Unread(pad, MillisecondsNow()) && open && driver == pad)
                {
                    CloseItself();
                }
                return buttons;
            }
            try
            {
                CloseIfOver();
                var down = held.Pad(pad, buttons);
                if (!open)
                {
                    return Chord(buttons, down) && Open(InputDevice.Controller, pad) ? 0 : held.Hand(buttons);
                }
                // A pad's first read after it opened is no press: a chord of the player's own that opened it comes as its
                // raw buttons only from here on (PadChordAliases).
                if (!settled.Add(pad) && down != 0)
                {
                    driver = pad;
                    Press(buttons, down);
                }
            }
            catch (Exception failure)
            {
                held.Pad(pad, buttons);
                Fail(failure);
            }
            return open ? 0 : held.Hand(buttons);
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            try
            {
                CloseIfOver();
                var down = held.Keys(keys);
                var live = bindings();
                var help = SecondKey.Of(keys, live.HelpKey, live.HelpSecondKey);
                if (!open)
                {
                    return help != 0 && down.Contains(help) && Open(Device(), null) ? [] : held.Hand(keys);
                }
                foreach (var key in down)
                {
                    PressKey(key, help);
                    if (!open)
                    {
                        break;
                    }
                }
            }
            catch (Exception failure)
            {
                held.Keys(keys);
                Fail(failure);
            }
            return open ? [] : held.Hand(keys);
        }
    }

    private void Press(int buttons, int down)
    {
        var cancel = Cancel() is var own && own != 0 ? own : PadB;
        if (Completes(cancel, buttons, down) || Chord(buttons, down) ||
            OwnChords().Any(chord => Completes(chord, buttons, down)))
        {
            Close();
        }
        else if ((down & PadUp) != 0)
        {
            Move(-1, InputDevice.Controller);
        }
        else if ((down & PadDown) != 0)
        {
            Move(1, InputDevice.Controller);
        }
    }

    private void PressKey(int key, int help)
    {
        if (key == Escape || (help != 0 && key == help))
        {
            Close();
        }
        else if (key == Up)
        {
            Move(-1, InputDevice.Keyboard);
        }
        else if (key == Down)
        {
            Move(1, InputDevice.Keyboard);
        }
    }

    private static bool Completes(int binding, int buttons, int down) =>
        KeyPress.HoldsChord(buttons, binding) && (down & binding) != 0;

    // The help key's chord held, with its last button down on this read, as KeyHelp takes it.
    private bool Chord(int buttons, int down)
    {
        var now = bindings();
        return KeyPress.HoldsChord(buttons, now.ChordButtons) && now.HelpButton != 0 && (down & now.HelpButton) != 0;
    }

    // False, with nothing kept, where it can't open: the help key's own line answers instead.
    private bool Open(InputDevice with, int? pad)
    {
        if (!on())
        {
            return false;
        }
        var here = moment();
        if (here.TimedRun)
        {
            return false;
        }
        var first = pages(with);
        if (first.Rows.Count == 0)
        {
            return false;
        }
        left = false;
        page = first;
        over = here;
        device = with;
        driver = pad;
        settled.Clear();
        index = 0;
        open = true;
        Say($"{page.Title} {Line(firstFocus: true)}{(page.After is { } more ? $". {more}" : "")}");
        Opened(with);
        return true;
    }

    private void Move(int by, InputDevice with)
    {
        if (with != device)
        {
            // The other device now: its names, from the same action on.
            device = with;
            var other = pages(with);
            if (other.Rows.Count > 0)
            {
                var does = page.Rows[index].Does;
                var same = other.Rows.TakeWhile(row => row.Does != does).Count();
                page = other;
                index = same < other.Rows.Count ? same : Math.Min(index, other.Rows.Count - 1);
            }
        }
        index = (index + by + page.Rows.Count) % page.Rows.Count;
        Say(Line(firstFocus: false));
    }

    private string Line(bool firstFocus)
    {
        var row = page.Rows[index];
        var line = $"{row.Does}: {row.Keys}";
        return Positions(firstFocus)
            ? string.Create(CultureInfo.InvariantCulture, $"{line}, {index + 1} of {page.Rows.Count}")
            : line;
    }

    private void CloseIfOver()
    {
        if (open && (left || over?.Holds(moment()) != true))
        {
            CloseItself();
        }
    }

    private void Close()
    {
        Shut();
        Say(ClosedText);
    }

    // After the action being read, not over it, so it never cuts off what the battle or the scene says first.
    private void CloseItself()
    {
        Shut();
        try
        {
            Say(ClosedText, interrupt: false);
        }
        catch (Exception failure)
        {
            Failed(failure.GetType().Name);
        }
    }

    // First of all, and with nothing that can fail, so the controls are back before anything is said.
    private void Shut()
    {
        open = false;
        over = null;
        driver = null;
        held.KeepAll();
    }

    private void Fail(Exception failure)
    {
        if (open)
        {
            CloseItself();
        }
        Failed(failure.GetType().Name);
    }

    // Off, or with a setting that can't be read, it holds nothing.
    private bool IsOn()
    {
        bool now;
        try
        {
            now = on();
        }
        catch (Exception)
        {
            now = false;
        }
        if (!now && (open || held.KeepsPad || held.KeepsKeys))
        {
            Shut();
            held.LetGo();
        }
        return now;
    }

    private void Say(string text, bool interrupt = true) =>
        speech.Announce(new Announcement(text, interrupt) { Kind = SpeechKind.Key });
}
