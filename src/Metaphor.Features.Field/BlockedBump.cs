using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The blocked-bump cue (#929, maintainer decision 2026-11-24): plays a generated low thud when move input
/// (the left stick or a movement key) is held in free roam while the player's position hasn't changed for
/// <see cref="ThresholdMilliseconds"/> (0.4 s), repeating at most once every <see cref="RepeatMilliseconds"/> (1.0 s),
/// against walls, people and small props alike. Silent outside free roam (menus, cutscenes, dialogue) via
/// <see cref="FreeRoamGate"/> (architecture rule 19), and never hides movement input from the game.</summary>
/// <remarks>With <see cref="SoundFeature.BumpRumble"/> (#915, testing) each thud also pulses the controller's
/// low-frequency motor for <see cref="RumbleMilliseconds"/>; the module gates the thud and the rumble each by its own
/// setting, and the bump is watched while either is on. Each bump is also handed to <c>bumped</c> (#2198, the
/// dev-mode bump log).</remarks>
[FeatureSetting<SoundFeature>(SoundFeature.BlockedBump, SoundFeature.BumpRumble)]
public sealed class BlockedBump : IInputControls, IStickControls
{
    /// <summary>How long move input must be held with no movement before the thud plays: 0.4 s.</summary>
    public const long ThresholdMilliseconds = 400;

    /// <summary>The shortest gap between two bump thuds while blocked: 1.0 s.</summary>
    public const long RepeatMilliseconds = 1000;

    /// <summary>Duration of the generated bump thud in milliseconds, and of its fallback tone when no file is loaded.
    /// </summary>
    public const int ThudMilliseconds = 90;

    /// <summary>Fallback low pitch when <c>bump.wav</c> is absent.</summary>
    public const double ThudHertz = 90;

    /// <summary>Volume of the bump thud within the sound cue volume.</summary>
    public const int ThudVolume = 100;

    /// <summary>The bump rumble's length (#915): the mod's own choice, a little longer than the thud so a pad's motor
    /// has time to spin up; whether it is felt clearly is <c>[NEEDS VERIFICATION]</c> by hand.</summary>
    public const int RumbleMilliseconds = 120;

    /// <summary>The bump rumble's low-frequency (left) motor speed, of 65,535 (#915): the mod's own choice, under half
    /// strength, <c>[NEEDS VERIFICATION]</c> by hand. The high-frequency motor stays off.</summary>
    public const ushort RumbleLowSpeed = 0x6000;

    /// <summary>Distance in game units that counts as movement and resets the blocked timer. The mod's own guess: that
    /// walking covers more than 15 units in <see cref="ThresholdMilliseconds"/> is <c>[NEEDS VERIFICATION]</c>, as no
    /// saved source or finding measures the player's walk speed.</summary>
    public const double MovedDistance = 15;

    /// <summary>Left-stick deflection (0 to 1) that counts as holding move input.</summary>
    public const double StickThreshold = 0.25;

    /// <summary>How long a pad's last pushed-stick read counts as held: a pad whose reads stop (unplugged, or every
    /// read not made, which <see cref="InputFrame.Sticks"/> doesn't hand on) stops counting as moving after this.
    /// </summary>
    public const long StickStaleMilliseconds = 250;

    // W, A, S, D and the arrow keys (VK_* in WinUser.h, Windows SDK 10.0.26100.0); Ctrl/Alt chords don't count. That
    // these are the game's keyboard movement keys is [NEEDS VERIFICATION]: no saved source lists the game's keyboard
    // map (docs/findings/placeholder-tags-name-file-positions.md says only that its tips name "the movement keys").
    private static readonly HashSet<int> MoveKeys = [0x57, 0x41, 0x53, 0x44, 0x25, 0x26, 0x27, 0x28];

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly NavSamples samples;
    private readonly Action<string>? log;
    private readonly IPadRumble rumble;
    private readonly FreeRoamGate roam;
    private readonly Action<int?, FieldPose>? bumped;
    // Each pad whose last made read pushed the left stick, and when.
    private readonly Dictionary<int, long> sticksMoving = [];
    private bool keysMoving;
    private FieldPose? anchor;
    private int? anchorMap;
    private long stuckSince;
    private long? lastBumpAt;
    private long? silenceFallbackAt;

    public BlockedBump(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, NavSamples? samples = null,
        Action<string>? log = null, IPadRumble? rumble = null, Action<int?, FieldPose>? bumped = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.samples = samples ?? NavSamples.None;
        this.log = log;
        this.rumble = rumble ?? NoPadRumble.Instance;
        this.bumped = bumped;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Hands the buttons on; a read not made (the pad gone) ends that pad's held stick at once.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            lock (gate)
            {
                sticksMoving.Remove(pad);
            }
        }
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var modifier = keys.Any(k => k is 0x11 or 0x12 or 0xA2 or 0xA3 or 0xA4 or 0xA5);
        var held = !modifier && keys.Any(MoveKeys.Contains);
        lock (gate)
        {
            keysMoving = held;
        }
        Evaluate();
        return keys;
    }

    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        var (x, y) = sticks.Left;
        var held = Math.Sqrt((x * x) + (y * y)) >= StickThreshold;
        lock (gate)
        {
            if (held)
            {
                sticksMoving[pad] = milliseconds();
            }
            else
            {
                sticksMoving.Remove(pad);
            }
        }
        Evaluate();
        return sticks;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it stays quiet.")]
    private void Evaluate()
    {
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                if (silenceFallbackAt is { } endAt && now >= endAt)
                {
                    silenceFallbackAt = null;
                    cues.Silence(ToneChannel.Bump);
                }
                if (!on() || !roam.Open())
                {
                    ResetAnchor(clearRepeat: true);
                    if (silenceFallbackAt is not null)
                    {
                        silenceFallbackAt = null;
                        cues.Silence(ToneChannel.Bump);
                    }
                    return;
                }
                if (!keysMoving && !StickHeld(now))
                {
                    ResetAnchor(clearRepeat: false);
                    return;
                }
                if (field.ReadPose() is not { } pose)
                {
                    ResetAnchor(clearRepeat: false);
                    return;
                }
                var map = field.MapId();
                var mapChanged = anchor is not null && map != anchorMap;
                if (anchor is not { } start || mapChanged)
                {
                    anchor = pose;
                    anchorMap = map;
                    stuckSince = now;
                    if (mapChanged)
                    {
                        lastBumpAt = null;
                    }
                    return;
                }
                if (Distance(start, pose) >= MovedDistance)
                {
                    anchor = pose;
                    stuckSince = now;
                    lastBumpAt = null;
                    return;
                }
                if (now - stuckSince < ThresholdMilliseconds)
                {
                    return;
                }
                if (lastBumpAt is { } last && now - last < RepeatMilliseconds)
                {
                    return;
                }
                lastBumpAt = now;
                var sample = samples.Bump();
                cues.Hold(ToneChannel.Bump, new HeldTone(ThudHertz, 0, ThudVolume, sample, Loops: false));
                rumble.Pulse(RumbleLowSpeed, 0, TimeSpan.FromMilliseconds(RumbleMilliseconds));
                if (sample is null)
                {
                    silenceFallbackAt = now + ThudMilliseconds;
                }
                bumped?.Invoke(map, pose);
                log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"blocked bump map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} at=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#})"));
            }
            catch (Exception)
            {
                ResetAnchor(clearRepeat: false);
            }
        }
    }

    // Whether any pad pushed its stick within StickStaleMilliseconds. Called under the gate.
    private bool StickHeld(long now)
    {
        foreach (var at in sticksMoving.Values)
        {
            if (now - at <= StickStaleMilliseconds)
            {
                return true;
            }
        }
        return false;
    }

    private void ResetAnchor(bool clearRepeat)
    {
        anchor = null;
        anchorMap = null;
        stuckSince = 0;
        if (clearRepeat)
        {
            lastBumpAt = null;
        }
    }

    private static double Distance(FieldPose a, FieldPose b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        double dz = a.Z - b.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }
}
