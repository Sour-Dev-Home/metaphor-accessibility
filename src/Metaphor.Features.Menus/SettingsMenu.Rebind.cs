namespace Metaphor.Features.Menus;

// Changing a key in F2 (#1166, the maintainer's decisions of 2026-11-30): a key row's Enter or A starts a capture; the
// next key, or button on a pad row, binds; Escape or B cancels, as do 10 s without a press; a clash asks to swap.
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
                return capturing is not null || asking is { Row: KeyBindingRow };
            }
        }
    }

    /// <summary>The clock a key row's wait is timed by, in milliseconds.</summary>
    public Func<long> MillisecondsNow { get; init; } = () => Environment.TickCount64;

    // A wait that ran out says so on the next read, with or without a press.
    private void CaptureTimeout()
    {
        if (capturing is { } capture && MillisecondsNow() - capture.Since >= CaptureMilliseconds)
        {
            capturing = null;
            Say("Nothing changed.");
        }
    }

    private void CancelCapture()
    {
        capturing = null;
        Say("Nothing changed.");
    }

    private void Bind(KeyBindingRow row, int code, bool reset)
    {
        capturing = null;
        var (change, refusal) = row.Bind(settings(), code, reset);
        if (change is null)
        {
            Say(refusal!);
            return;
        }
        if (change.Ask is { } question)
        {
            asking = (row, change);
            Say(question);
            return;
        }
        Commit(row, change);
    }

    // Delete or X on a key row: its default back, asking to swap if that clashes now.
    private bool Reset()
    {
        var active = ActiveRows();
        index = Math.Clamp(index, 0, Math.Max(0, active.Count - 1));
        if (active[index] is not KeyBindingRow row)
        {
            return false;
        }
        Bind(row, row.Binding.Default, reset: true);
        return true;
    }

    // Shift, Ctrl, Alt or a Windows key alone: the start of a combination, which F2 doesn't bind, so the wait goes on.
    // Codes from WinUser.h (Windows SDK 10.0.26100.0).
    private static bool IsModifier(int key) => key is 0x10 or 0x11 or 0x12 or (>= 0xA0 and <= 0xA5) or 0x5B or 0x5C;
}
