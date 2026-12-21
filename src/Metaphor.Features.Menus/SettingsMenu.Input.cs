using Metaphor.Core.Input;

namespace Metaphor.Features.Menus;

// The settings menu's keys and buttons: which press opens, moves, changes or closes it (#754, #959, #1098).
public sealed partial class SettingsMenu
{
    // Virtual-key codes (VK_* in WinUser.h, Windows SDK 10.0.26100.0). The game's keyboard read lists each when held:
    // it skips only codes in two bit tables, below 32 (0xF7E71000, which leaves Enter 0x0D and Escape 0x1B) and from
    // 0xA6, so the arrows, Page Up and Down and either Shift (0xA0, 0xA1) are listed
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95).
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int KeyN = 0x4E;
    private const int KeyY = 0x59;
    private const int PageUp = 0x21;
    private const int PageDown = 0x22;
    private const int Left = 0x25;
    private const int Up = 0x26;
    private const int Right = 0x27;
    private const int Down = 0x28;
    private const int Delete = 0x2E;
    private const int LeftShift = 0xA0;
    private const int RightShift = 0xA1;

    // The game's pad mask on build 548ddc95 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int PadUp = 0x0010;
    private const int PadDown = 0x0040;
    private const int PadLeft = 0x0080;
    private const int PadRight = 0x0020;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;
    private const int PadX = 0x8000;
    private const int PadLb = 0x0400;
    private const int PadRb = 0x0800;
    private const int PadLt = 0x0100;
    private const int PadRt = 0x0200;

    public void WindowRead(long? currentMessage)
    {
        lock (gate)
        {
            window = currentMessage;
        }
    }

    public void KeysUnread()
    {
        lock (gate)
        {
            held.KeysUnread();
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            lock (gate)
            {
                held.Unread(pad, MillisecondsNow());
            }
            return buttons;
        }
        lock (gate)
        {
            var down = held.Pad(pad, buttons);
            if (!open)
            {
                var now = bindings();
                if (now.ChordButtons != 0 && now.SettingsButton != 0 &&
                    (buttons & now.ChordButtons) == now.ChordButtons && (down & now.SettingsButton) != 0)
                {
                    Open();
                    return 0;
                }
                return held.Hand(buttons);
            }
            CaptureTimeout();
            if (capturing is { Row: PadChordRow chordRow })
            {
                // A chord row waiting (#1188): the buttons held, then let go.
                CaptureChord(chordRow, pad, buttons, down);
                return 0;
            }
            if (capturing is { Row: KeyBindingRow captureRow })
            {
                // A key row waiting (#1166): B cancels; a pad row binds the next button, a key row waits for a key.
                if ((down & PadB) != 0)
                {
                    CancelCapture();
                }
                else if (captureRow.Binding.Buttons && down != 0)
                {
                    Bind(captureRow, down & -down, reset: false);
                }
                return 0;
            }
            if (asking is not null)
            {
                // A Yes or No question (#1174): A is Yes, B is No, any other press asks again.
                if (down != 0)
                {
                    Answer((down & PadA) != 0 ? true : (down & PadB) != 0 ? false : null);
                }
                return 0;
            }
            var said = details().DetailsButtons;
            if ((down & PadB) != 0)
            {
                Close();
                held.KeepPad(buttons);
            }
            else if ((down & PadUp) != 0)
            {
                Move(-1);
            }
            else if ((down & PadDown) != 0)
            {
                Move(1);
            }
            else if ((down & PadLeft) != 0)
            {
                Change(-1);
            }
            else if ((down & PadRight) != 0)
            {
                Change(1);
            }
            else if ((down & PadA) != 0)
            {
                Activate();
                if (!open)
                {
                    // A row that closed the menu on A (#1199): the held A stays kept until let go, as after B.
                    held.KeepPad(buttons);
                }
            }
            else if ((down & PadLb) != 0)
            {
                Section(-1);
            }
            else if ((down & PadRb) != 0)
            {
                Section(1);
            }
            else if ((down & PadLt) != 0)
            {
                Group(-1);
            }
            else if ((down & PadRt) != 0)
            {
                Group(1);
            }
            else if ((down & PadX) != 0 && Reset())
            {
                // A key row's default back (#1166).
            }
            else if (said != 0 && (buttons & said) == said && (down & said) != 0)
            {
                ReadMore();
            }
            return 0;
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            var down = held.Keys(keys);
            var live = bindings();
            var openKey = SecondKey.Of(keys, live.SettingsKey, live.SettingsSecondKey);
            if (!open)
            {
                if (openKey != 0 && down.Contains(openKey))
                {
                    Open();
                    return [];
                }
                return held.Hand(keys);
            }
            var shift = keys.Contains(LeftShift) || keys.Contains(RightShift);
            var steps = shift ? ShiftSteps : 1;
            var menu = details();
            var more = SecondKey.Of(keys, menu.DetailsKey, menu.DetailsSecondKey);
            CaptureTimeout();
            // A key pressed with the Enter that starts a wait isn't its answer: only a later read's press is.
            var waiting = capturing is not null;
            foreach (var key in down)
            {
                if (capturing is { } capture)
                {
                    if (!waiting)
                    {
                        continue;
                    }
                    // A key row waiting (#1166): Escape cancels; a key row binds the next key but a modifier alone.
                    // A chord row (#1188) takes only Escape from the keyboard.
                    if (key == Escape)
                    {
                        CancelCapture();
                        break;
                    }
                    if (capture.Row is KeyBindingRow { Binding.Buttons: false } keyRow && !IsModifier(key))
                    {
                        Bind(keyRow, key, reset: false);
                        break;
                    }
                    continue;
                }
                if (asking is not null)
                {
                    // A Yes or No question (#1174): Y or Enter is Yes, N or Escape is No, any other key asks again.
                    Answer(key is KeyY or Enter ? true : key is KeyN or Escape ? false : null);
                    continue;
                }
                if (key == Escape || (openKey != 0 && key == openKey))
                {
                    Close();
                    held.KeepKeys(keys);
                    break;
                }
                switch (key)
                {
                    case Up:
                        Move(-1);
                        break;
                    case Down:
                        Move(1);
                        break;
                    case Left:
                        Change(-steps);
                        break;
                    case Right:
                        Change(steps);
                        break;
                    case Enter:
                        Activate();
                        if (!open)
                        {
                            held.KeepKeys(keys);
                        }
                        break;
                    // Page Up and Page Down step through the sub-groups (#1098); with Shift, the sections.
                    case PageUp when shift:
                        Section(-1);
                        break;
                    case PageDown when shift:
                        Section(1);
                        break;
                    case PageUp:
                        Group(-1);
                        break;
                    case PageDown:
                        Group(1);
                        break;
                    case Delete when Reset():
                        break;
                    default:
                        if (more != 0 && key == more)
                        {
                            ReadMore();
                        }
                        break;
                }
            }
            return [];
        }
    }
}
