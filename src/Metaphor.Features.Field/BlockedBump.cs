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
[FeatureSetting<FieldFeature>(FieldFeature.BlockedBump)]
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
    public const int ThudVolume = 85;

    /// <summary>Distance in game units that counts as movement and resets the blocked timer.</summary>
    public const double MovedDistance = 15;

    /// <summary>Left-stick deflection (0 to 1) that counts as holding move input.</summary>
    public const double StickThreshold = 0.25;

    // W, A, S, D and the arrow keys (VK_* in WinUser.h, Windows SDK 10.0.26100.0); Ctrl/Alt chords don't count.
    private static readonly HashSet<int> MoveKeys = [0x57, 0x41, 0x53, 0x44, 0x25, 0x26, 0x27, 0x28];

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly NavSamples samples;
    private readonly Action<string>? log;
    private readonly FreeRoamGate roam;
    private readonly HashSet<int> sticksMoving = [];
    private bool keysMoving;
    private FieldPose? anchor;
    private int? anchorMap;
    private long stuckSince;
    private long? lastBumpAt;
    private long? silenceFallbackAt;

    public BlockedBump(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, NavSamples? samples = null,
        Action<string>? log = null)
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
        roam = new FreeRoamGate(field);
    }

    public int Pad(int pad, int buttons, bool made) => buttons;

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
                sticksMoving.Add(pad);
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
                if (!keysMoving && sticksMoving.Count == 0)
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
                if (sample is null)
                {
                    silenceFallbackAt = now + ThudMilliseconds;
                }
                log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"blocked bump map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} at=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#})"));
            }
            catch (Exception)
            {
                ResetAnchor(clearRepeat: false);
            }
        }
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
