using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

// Changing a key in F2 (#1166, the maintainer's decisions of 2026-11-30): a key row's Enter or A starts a capture; the
// next key, or button on a pad row, binds; Escape or B cancels, as do 10 s without a press; a clash asks to swap. A
// chord row (#1188) takes the buttons held together, on their release.
public sealed partial class SettingsMenu
{
    /// <summary>How long a key row waits for the new key before it gives up (#1166).</summary>
    public const int CaptureMilliseconds = 10_000;

    /// <summary>Whether a key row is waiting for its new key or asking to swap (#1166): the controls ahead of the menu
    /// (the help and mark keys) then leave every read to it, so their own keys can be bound
    /// (<see cref="RebindingPause"/>).</summary>
    public bool TakesEveryKey
    {
        get
        {
            lock (gate)
            {
                return capturing is not null || asking is { Row: KeyBindingRow or PadChordRow };
            }
        }
    }

    /// <summary>The clock a key row's wait is timed by, in milliseconds: the mod's clock (#1872).</summary>
    public required Func<long> MillisecondsNow { get; init; }

    // A wait that ran out says so on the next read, with or without a press; not while a chord is being held.
    private void CaptureTimeout()
    {
        if (capturing is { } capture && (capture.Row is not PadChordRow || chordHeld == 0) &&
            MillisecondsNow() - capture.Since >= CaptureMilliseconds)
        {
            capturing = null;
            Say("Nothing changed.");
        }
    }

    private void CancelCapture()
    {
        capturing = null;
        chordHeld = 0;
        Say("Nothing changed.");
    }

    // The buttons pressed since a chord row's wait began (#1188).
    private int chordHeld;
    private int chordPad;

    private void StartChord(PadChordRow row)
    {
        capturing = (row, MillisecondsNow());
        chordHeld = 0;
        Say($"Hold the buttons for {row.Does}, then let go. B alone cancels.");
    }

    // A chord row waiting (#1188, the maintainer's conditions): every button pressed since the wait began is the chord,
    // set once all of them are let go. B pressed and let go alone cancels, so B with others is part of a chord. A
    // button held from before the wait, such as the A that started it, isn't part of it.
    // Once a chord has begun, only its pad's reads count: a second pad's idle read is no letting go.
    private void CaptureChord(PadChordRow row, int pad, int buttons, int down)
    {
        if (chordHeld != 0 && pad != chordPad)
        {
            return;
        }
        if (chordHeld == 0 && down != 0)
        {
            chordPad = pad;
        }
        chordHeld |= down;
        if (chordHeld == 0 || (buttons & chordHeld) != 0)
        {
            return;
        }
        var chord = chordHeld;
        chordHeld = 0;
        if (chord == PadB)
        {
            CancelCapture();
            return;
        }
        Settle(row, row.Bind(settings(), chord));
    }

    private void Bind(KeyBindingRow row, int code, bool reset) => Settle(row, row.Bind(settings(), code, reset));

    // A binding's outcome: refused and said, asked about, or saved.
    private void Settle(PlayerSetting row, (SettingChange? Change, string? Refusal) result)
    {
        capturing = null;
        var (change, refusal) = result;
        if (change is null)
        {
            Say(refusal!);
            return;
        }
        if (change.Ask is { } question)
        {
            asking = (row, change);
            SayQuestion(question);
            return;
        }
        Commit(row, change);
    }

    // Delete or X on a key row: its default back, asking to swap if that clashes now.
    private bool Reset()
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        if (active[index] is PadChordRow chords)
        {
            // Its own chords cleared (#1188); the action's own keys stay.
            Settle(chords, chords.Clear(settings()));
            return true;
        }
        if (active[index] is KeyBindingRow row)
        {
            Bind(row, row.Binding.Default, reset: true);
            return true;
        }
        return ResetSetting(active[index]);
    }

    // Delete or X on any other row with a value (#2068): the mod's default back, saved, and said with "default"; a row
    // already there says so and writes nothing. The one row, so nothing else the player set is touched.
    private bool ResetSetting(PlayerSetting row)
    {
        if (row.ToDefault(settings()) is not { } change)
        {
            // A row with no value of its own (an action, the sound library, Preset): nothing changes, and it says so.
            Say($"{row.Spoken} has no setting to reset.");
            return true;
        }
        var value = row.Value(ModSettings.Defaults);
        if (row.Value(settings()) == value)
        {
            Say($"{row.Spoken}, {value}, already the default.");
            return true;
        }
        Commit(row, change with { Said = $"{value}, default, saved." });
        return true;
    }

    // Shift, Ctrl, Alt or a Windows key alone: the start of a combination, which F2 doesn't bind, so the wait goes on.
    // Codes from WinUser.h (Windows SDK 10.0.26100.0).
    private static bool IsModifier(int key) => key is 0x10 or 0x11 or 0x12 or (>= 0xA0 and <= 0xA5) or 0x5B or 0x5C;
}
