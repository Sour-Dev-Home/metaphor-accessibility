using System.Globalization;
using Metaphor.Core.Input;

namespace Metaphor.Core.Battle;

/// <summary>The Synthesis hold probe (#1547): a Synthesis plays through its own <c>[SyntheseSequence] Main Task</c>,
/// whose per-frame update the hook layer can skip, so skipping it before the sequence's first state holds the cut-in
/// before its camera starts (docs/findings/battle-synthesis-hold-static.md; never tried in the game,
/// <c>[NEEDS VERIFICATION]</c>). This decides, for each update, whether to skip it: a new run of a sequence at state 0
/// in battle starts a hold, which a fresh A or Enter press (kept from the game until let go) or the timeout ends. One
/// hold at a time, once per run; while it's on, <see cref="Scale"/> also holds the battle's frame time. It logs every
/// move banner's skill and every new sequence, held or not, so the log shows whether an ordinary skill ever runs this
/// task. Each line is ids and numbers, no game text. Thread-safe: updates,
/// banners and input reads may come from different game threads.</summary>
public sealed class SynthesisHold : IInputControls
{
    /// <summary>The game's own bit for A in the pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// </summary>
    public const int A = 0x4000;

    /// <summary>The banner kind that names a move by its skill id (as <c>BattleBanners.MoveKind</c>).</summary>
    public const int MoveKind = 0;

    /// <summary>The hold when the opt-in file names none.</summary>
    public const int DefaultSeconds = 5;

    /// <summary>The longest hold the opt-in file may ask for.</summary>
    public const int MaxSeconds = 60;

    // Enter's key code (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md); the keyboard is one more source.
    private const int EnterKey = 0x0D;
    private const int KeyboardSource = -1;

    // Sequences whose run was logged; cleared when full, so a long session doesn't grow it.
    private const int SeenLimit = 256;

    private readonly long holdMilliseconds;
    private readonly Func<long> now;
    private readonly Action<string> log;
    private readonly Lock gate = new();
    private readonly Dictionary<long, (long Task, int State)> runs = [];
    private readonly HashSet<int> down = [];
    private readonly HashSet<int> swallowing = [];

    private int? skill;
    private (long Sequence, long Since, int Calls)? held;

    // The scale calls answered 0 in the current hold; 0 until the first.
    private int scaleCalls;

    /// <summary>A hold of <paramref name="holdMilliseconds"/>, timed by <paramref name="now"/> in milliseconds, whose
    /// lines go to <paramref name="log"/>.</summary>
    public SynthesisHold(long holdMilliseconds, Func<long> now, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(log);
        this.holdMilliseconds = holdMilliseconds;
        this.now = now;
        this.log = log;
    }

    /// <summary>The hold in seconds the opt-in file's <paramref name="text"/> asks for: a whole number from 1 to
    /// <see cref="MaxSeconds"/>, else <see cref="DefaultSeconds"/>.</summary>
    public static int Seconds(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
        value is > 0 and <= MaxSeconds
            ? value
            : DefaultSeconds;

    /// <summary>The battle showed a banner of <paramref name="kind"/> and <paramref name="id"/>: a move banner is logged
    /// as an arm line and names the skill the next sequence is logged with. It doesn't gate the hold: a new run at state
    /// 0 is held with or without one, so the log shows whether the banner comes first.</summary>
    public void Banner(int kind, int id)
    {
        if (kind != MoveKind)
        {
            return;
        }
        lock (gate)
        {
            Expire();
            skill = id;
            log(string.Create(CultureInfo.InvariantCulture, $"synthesis arm skill={id}"));
        }
    }

    /// <summary>One call of the main task's update, for <paramref name="task"/>, whose sequence is
    /// <paramref name="sequence"/> at <paramref name="state"/>: true when the hook skips it (a hold starts or goes on),
    /// false when the game's update runs.</summary>
    public bool Update(long task, long sequence, int state, bool inBattle)
    {
        lock (gate)
        {
            if (held is { } hold && hold.Sequence == sequence)
            {
                if (!inBattle)
                {
                    Release("battle-end");
                    return false;
                }
                if (now() - hold.Since >= holdMilliseconds)
                {
                    held = hold with { Calls = hold.Calls + 1 };
                    Release("timeout");
                    return false;
                }
                held = hold with { Calls = hold.Calls + 1 };
                return true;
            }
            if (!NewRun(task, sequence, state))
            {
                return false;
            }
            var named = skill is { } id ? id.ToString(CultureInfo.InvariantCulture) : "-";
            log(string.Create(CultureInfo.InvariantCulture,
                $"synthesis seq task=0x{task:x} seq=0x{sequence:x} state={state} skill={named}"));
            if (state != 0 || !inBattle || held is not null)
            {
                return false;
            }
            held = (sequence, now(), 1);
            log(string.Create(CultureInfo.InvariantCulture,
                $"synthesis hold-start task=0x{task:x} seq=0x{sequence:x} skill={named}"));
            return true;
        }
    }

    /// <summary>One call of the battle's frame-time scale <c>0x2023f0</c> on <paramref name="self"/>: 0 while a hold is
    /// on, as the game itself answers while the Camp status is open, so the battle's cutscene and actions stand still
    /// with the held sequence; otherwise <paramref name="original"/>'s answer. A hold past its timeout is released here
    /// too, so the scale comes back even if the task stops being called.</summary>
    public double Scale(nint self, Func<nint, double> original)
    {
        ArgumentNullException.ThrowIfNull(original);
        lock (gate)
        {
            Expire();
            if (held is { } hold)
            {
                if (scaleCalls == 0)
                {
                    log(string.Create(CultureInfo.InvariantCulture,
                        $"synthesis scale-hold start seq=0x{hold.Sequence:x}"));
                }
                scaleCalls++;
                return 0;
            }
        }
        return original(self);
    }

    public int Pad(int pad, int buttons, bool made)
    {
        var pressed = made && (buttons & A) != 0;
        return Read(pad, pressed, "a") ? buttons & ~A : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return Read(KeyboardSource, keys.Contains(EnterKey), "enter") ? [.. keys.Where(key => key != EnterKey)] : keys;
    }

    // Whether this read's confirm is kept from the game: the press that releases a hold, until it's let go. A confirm
    // already down when the hold started (the one that chose the Synthesis) isn't a fresh press.
    private bool Read(int source, bool pressed, string key)
    {
        lock (gate)
        {
            Expire();
            if (!pressed)
            {
                down.Remove(source);
                swallowing.Remove(source);
                return false;
            }
            if (swallowing.Contains(source))
            {
                return true;
            }
            var fresh = down.Add(source);
            if (!fresh || held is null)
            {
                return false;
            }
            swallowing.Add(source);
            Release("press key=" + key);
            return true;
        }
    }

    // Under the gate: a run is new when its sequence wasn't seen, comes with another task, or is back at state 0.
    private bool NewRun(long task, long sequence, int state)
    {
        if (runs.Count >= SeenLimit)
        {
            runs.Clear();
        }
        var isNew = !runs.TryGetValue(sequence, out var last) || last.Task != task || (last.State != 0 && state == 0);
        runs[sequence] = (task, state);
        return isNew;
    }

    // Under the gate: a hold whose task stopped being called (the battle ended, the task went) times out on the next
    // input read or banner, so it neither blocks later holds nor takes a later press.
    private void Expire()
    {
        if (held is { } hold && now() - hold.Since >= holdMilliseconds)
        {
            Release("timeout");
        }
    }

    // Under the gate.
    private void Release(string reason)
    {
        var hold = held!.Value;
        var scaled = scaleCalls;
        held = null;
        scaleCalls = 0;
        log(string.Create(CultureInfo.InvariantCulture,
            $"synthesis hold-release seq=0x{hold.Sequence:x} reason={reason} after={now() - hold.Since}ms calls={hold.Calls}"));
        if (scaled > 0)
        {
            log(string.Create(CultureInfo.InvariantCulture,
                $"synthesis scale-hold release seq=0x{hold.Sequence:x} calls={scaled}"));
        }
    }
}
