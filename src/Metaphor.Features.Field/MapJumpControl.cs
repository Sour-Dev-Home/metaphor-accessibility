using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The dev-mode map jump (#2055, ADR 0036), for test saves only. Minus, or RB with View, goes to the next place
/// of <see cref="MapJumpTargets"/> and says what it expects. Equals, or RB with Menu, warns that the autosave will be
/// overwritten and waits; a second, separate press between <see cref="SettleMilliseconds"/> and
/// <see cref="ConfirmMilliseconds"/> later asks <see cref="MapJumps"/> for that one request, which the field frame makes.
/// One press does nothing else, and nothing is ever asked twice. A press outside free roam, while the player's input is
/// locked or while a jump is pending is refused, with the reason said.
/// <para>Each step writes one log line, <c>map jump: request=N target=ID map=M position=P result=R reason=W</c>, the
/// same fields in the same order, so a program can follow a request by its number.</para>
/// <para>The keys: minus and equals are in no mod default and in no game default the saved table lists
/// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md). The chords: RB is the field's category layer, which has
/// no View or Menu; the pad counts only with exactly the chord held. RB is <c>0x0800</c>, View <c>0x0001</c> and Menu
/// <c>0x0008</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, game build 548ddc95…, Steam 18330018).</para>
/// <para>The idea of a hidden tester that reaches a place through the game's own functions is Unseen Desire's
/// (github.com/AquaRose7/unseen-desire, GPL-3.0, <c>a849efc9baa7fd12f665f66d782ebe139b64c199</c>,
/// <c>p5r.accessibility/Components/BattleTest.cs</c> lines 9-121 and <c>Native/Flow.cs</c> lines 8-21). No code is
/// copied; the confirmation, the refusals and the log are ours.</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.MapJump)]
public sealed class MapJumpControl : IInputControls
{
    /// <summary>Minus (VK_OEM_MINUS): the next target.</summary>
    public const int NextKey = 0xBD;

    /// <summary>Equals (VK_OEM_PLUS): jump, then confirm.</summary>
    public const int JumpKey = 0xBB;

    /// <summary>RB with View: the next target.</summary>
    public const int NextChord = RightShoulder | 0x0001;

    /// <summary>RB with Menu: jump, then confirm.</summary>
    public const int JumpChord = RightShoulder | 0x0008;

    /// <summary>A second press sooner than this after the first is taken for a bounce or a double tap.</summary>
    public const long SettleMilliseconds = 1000;

    /// <summary>How long after the first press the second one still confirms.</summary>
    public const long ConfirmMilliseconds = 10_000;

    /// <summary>How long the field frame has to take the request before it is taken back.</summary>
    public const long FrameMilliseconds = 3000;

    /// <summary>How long the game has to reach free roam on the target map.</summary>
    public const long ArrivalMilliseconds = 60_000;

    private const int RightShoulder = 0x0800;

    private readonly Lock gate = new();
    private readonly IReadOnlyList<MapJumpTarget> targets;
    private readonly IFieldReads field;
    private readonly FreeRoamGate roam;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private readonly Func<long> milliseconds;
    private readonly Action<string>? log;
    private readonly KeyPress next = new();
    private readonly KeyPress jump = new();
    private readonly Queue<string> lines = new();
    private int chosen = -1;
    private int numbers;
    private Jump? armed;
    private Jump? pending;

    /// <param name="devMode">Dev mode (ADR 0034).</param>
    /// <param name="targets">The places it may go: <see cref="MapJumpTargets.All"/>.</param>
    /// <param name="field">The game's own field reads, before the mod's gates.</param>
    /// <param name="announcer">Where its lines are said.</param>
    /// <param name="on">Whether its setting is on.</param>
    /// <param name="milliseconds">The clock.</param>
    /// <param name="log">Takes each request's and outcome's line.</param>
    public MapJumpControl(DevMode devMode, IReadOnlyList<MapJumpTarget> targets, IFieldReads field,
        IAnnouncer announcer, Func<bool> on, Func<long> milliseconds, Action<string>? log)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentOutOfRangeException.ThrowIfZero(targets.Count);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.targets = targets;
        this.field = field;
        this.announcer = announcer;
        this.on = on;
        this.milliseconds = milliseconds;
        this.log = log;
        roam = new(field);
        Requests = new(devMode, on, FrameRefusal);
    }

    /// <summary>The map jump (#2055, ADR 0036), in dev mode only: its request port for the field frame hook and its keys;
    /// nothing at all without dev mode.</summary>
    public static void AddTo(FeatureContext context, IFieldReads field)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.DevMode.IsOn)
        {
            return;
        }
        var jump = new MapJumpControl(context.DevMode, MapJumpTargets.All, field,
            context.Output(FieldFeature.MapJump).Now, () => context.Settings.Current.IsOn(FieldFeature.MapJump),
            context.Clock, context.Log is { } log ? log.FieldRead : null);
        context.Provide(jump.Requests);
        context.AddControls(jump);
    }

    /// <summary>The request the field frame takes.</summary>
    public MapJumps Requests { get; }

    /// <summary>Takes one read of the pad: exactly the chord acts, and its last button is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var acting = on();
        var nextHeld = acting && buttons == NextChord;
        var jumpHeld = acting && buttons == JumpChord;
        Pressed(pad, nextHeld, jumpHeld);
        return nextHeld || jumpHeld ? RightShoulder : buttons;
    }

    /// <summary>Takes one read of the keys: follows the jump under way, then takes the two keys, hidden while held.
    /// </summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var acting = on();
        lock (gate)
        {
            Follow(acting);
        }
        var nextHeld = acting && next.Holds(keys, NextKey);
        var jumpHeld = acting && jump.Holds(keys, JumpKey);
        Pressed(KeyPress.KeyboardSource, nextHeld, jumpHeld);
        return nextHeld || jumpHeld ? [.. keys.Where(key => key is not (NextKey or JumpKey))] : keys;
    }

    private void Pressed(int source, bool nextHeld, bool jumpHeld)
    {
        lock (gate)
        {
            var nextPressed = next.Update(source, nextHeld);
            var jumpPressed = jump.Update(source, jumpHeld);
            if (nextPressed)
            {
                Choose();
            }
            else if (jumpPressed)
            {
                Press();
            }
        }
        Speak();
    }

    // A target change drops a warning already given, which was for the old target.
    private void Choose()
    {
        if (armed is { } old)
        {
            armed = null;
            Log(old, "cancelled", "target-changed");
        }
        chosen = (chosen + 1) % targets.Count;
        var target = targets[chosen];
        lines.Enqueue(string.Create(CultureInfo.InvariantCulture,
            $"{Place(target)}, {chosen + 1} of {targets.Count}. Expects {target.Expects} Otherwise, {target.Risk}"));
    }

    private void Press()
    {
        if (chosen < 0)
        {
            lines.Enqueue("No map chosen. Choose one first.");
            return;
        }
        var now = milliseconds();
        Expire(now, acting: true);
        if (armed is { } first)
        {
            if (now - first.At < SettleMilliseconds)
            {
                Log(first, "ignored", "too-soon");
                return;
            }
            armed = null;
            if (!Refused(first))
            {
                Ask(first with { From = field.MapId(), At = now });
            }
            return;
        }
        var jumping = new Jump(++numbers, targets[chosen], null, now);
        if (Refused(jumping))
        {
            return;
        }
        armed = jumping;
        Log(jumping, "armed", "none");
        lines.Enqueue($"{Place(jumping.Target)}. The autosave will be overwritten. Press again to confirm.");
    }

    private bool Refused(Jump jumping)
    {
        var why = pending is not null ? "jump-pending" : Refusal() ??
            (field.MapId() is not { } here ? "map-unread" : here == jumping.Target.Map ? "already-there" : null);
        if (why is null)
        {
            return false;
        }
        Log(jumping, "refused", why);
        lines.Enqueue(RefusedLine(why));
        return true;
    }

    // Asked on each press and again on the game's frame: an unread lock refuses as a locked one does.
    private string? Refusal() =>
        !roam.Open() ? "not-free-roam"
        : field.InputLockState() switch { null => "input-lock-unread", true => "input-locked", false => null };

    // On the game's thread, the last word before the call: still the jump under way, and still on the map it was confirmed
    // on. Its log line comes before the call, so a log that ends there says the game stopped inside it.
    private string? FrameRefusal()
    {
        lock (gate)
        {
            if (pending is not { } jumping)
            {
                return "ended";
            }
            var why = Refusal() ??
                (field.MapId() is not { } here ? "map-unread" : here == jumping.From ? null : "map-changed");
            if (why is null)
            {
                Log(jumping, "calling", "none");
            }
            return why;
        }
    }

    private void Ask(Jump jumping)
    {
        pending = jumping;
        // Before the request, so its line comes ahead of the frame's.
        Log(jumping, "requested", "none");
        if (Requests.Request(new(jumping.Target.Map, jumping.Target.Position,
            id => Called(jumping.Number, id), why => Dropped(jumping.Number, why))))
        {
            lines.Enqueue($"Jumping to {Place(jumping.Target)}.");
            return;
        }
        End(jumping, "refused", "not-allowed", RefusedLine("not-allowed"));
    }

    // On the game's thread, so nothing is said here.
    private void Called(int number, int id)
    {
        lock (gate)
        {
            if (pending is { } jumping && jumping.Number == number)
            {
                Log(jumping, "called", string.Create(CultureInfo.InvariantCulture, $"id-{id}"));
            }
        }
    }

    // On the game's thread too: the next read of the keys says it.
    private void Dropped(int number, string why)
    {
        lock (gate)
        {
            if (pending is { } jumping && jumping.Number == number)
            {
                End(jumping, "refused", why, RefusedLine(why));
            }
        }
    }

    private void Follow(bool acting)
    {
        if (armed is null && pending is null)
        {
            return;
        }
        var now = milliseconds();
        Expire(now, acting);
        if (pending is not { } jumping)
        {
            return;
        }
        var waited = now - jumping.At;
        if (waited > FrameMilliseconds && Requests.Withdraw())
        {
            End(jumping, "failed", "no-field-frame", "Map jump failed: the field didn't take it.");
            return;
        }
        var map = field.MapId();
        if (map is { } here && here != jumping.From && roam.Open())
        {
            if (Requests.Withdraw())
            {
                End(jumping, "refused", "map-changed", RefusedLine("map-changed"));
            }
            else if (here == jumping.Target.Map)
            {
                End(jumping, "arrived", "none", $"Arrived at {Place(jumping.Target)}. Test state, don't save.");
            }
            else
            {
                End(jumping, "elsewhere", string.Create(CultureInfo.InvariantCulture, $"map-{here}"), string.Create(
                    CultureInfo.InvariantCulture, $"Map jump ended on map {here}. Test state, don't save."));
            }
            return;
        }
        if (waited > ArrivalMilliseconds)
        {
            End(jumping, "timeout", map == jumping.Target.Map ? "no-free-roam" : "no-arrival",
                "Map jump not finished after a minute. Test state, don't save.");
        }
    }

    // With the setting off nothing is said, only logged.
    private void Expire(long now, bool acting)
    {
        if (armed is not { } first || (acting && now - first.At <= ConfirmMilliseconds))
        {
            return;
        }
        armed = null;
        Log(first, "cancelled", acting ? "not-confirmed" : "setting-off");
        if (acting)
        {
            lines.Enqueue("Map jump cancelled.");
        }
    }

    // A request still waiting goes with its jump, so the frame can't make it later.
    private void End(Jump jumping, string result, string reason, string line)
    {
        pending = null;
        Requests.Withdraw();
        Log(jumping, result, reason);
        lines.Enqueue(line);
    }

    private void Log(Jump jumping, string result, string reason) => log?.Invoke(string.Create(
        CultureInfo.InvariantCulture,
        $"map jump: request={jumping.Number} target={jumping.Target.Id} map={jumping.Target.Map} " +
        $"position={jumping.Target.Position} result={result} reason={reason}"));

    // Outside the lock, so a slow voice never holds the game's frame.
    private void Speak()
    {
        while (true)
        {
            string? line;
            lock (gate)
            {
                if (!lines.TryDequeue(out line))
                {
                    return;
                }
            }
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }

    private static string Place(MapJumpTarget target) =>
        string.Create(CultureInfo.InvariantCulture, $"{target.Name}, map {target.Map}");

    private static string RefusedLine(string why) => "Map jump refused: " + why switch
    {
        "jump-pending" => "a jump is still pending.",
        "not-free-roam" => "you are not in free roam.",
        "input-locked" => "the game has locked your controls. Try again.",
        "input-lock-unread" => "the control lock can't be read.",
        "map-unread" => "the current map can't be read.",
        "already-there" => "you are already on that map.",
        "map-changed" => "the map changed first.",
        "no-function" => "restart the game with the setting on.",
        _ => "it isn't allowed now.",
    };

    private sealed record Jump(int Number, MapJumpTarget Target, int? From, long At);
}
