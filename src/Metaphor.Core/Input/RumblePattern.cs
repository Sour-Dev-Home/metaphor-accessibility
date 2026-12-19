using Metaphor.Core.Navigation;

namespace Metaphor.Core.Input;

/// <summary>One step of a <see cref="RumblePattern"/>: XInput's left, low-frequency motor at <paramref name="Low"/>
/// and its right, high-frequency one at <paramref name="High"/>, each 0 (off) to 65,535 (full), for
/// <paramref name="Length"/> (<c>docs/raw-sources/xinput-set-state-2026-12-09.md</c>). A step with both motors at 0 is
/// a gap.</summary>
public sealed record RumbleStep(ushort Low, ushort High, TimeSpan Length);

/// <summary>A short run of <see cref="RumbleStep"/>s played one after another, then the motors stop (#2288).</summary>
public sealed class RumblePattern
{
    /// <summary>A pattern of <paramref name="steps"/>; each must last longer than zero, and there must be one.</summary>
    public RumblePattern(params RumbleStep[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Length == 0 || Array.Exists(steps, step => step is null || step.Length <= TimeSpan.Zero))
        {
            throw new ArgumentException("a rumble pattern needs steps that each last longer than zero", nameof(steps));
        }
        Steps = [.. steps];
    }

    /// <summary>The steps, in order.</summary>
    public IReadOnlyList<RumbleStep> Steps { get; }

    /// <summary>Whether it gives way to the alerts, the patterns that don't (#2296): a background cue such as the
    /// beacon's heartbeat, dropped by <see cref="RumblePulse"/> during or just after an alert so it never cuts one short
    /// or blurs into it.</summary>
    public bool Yields { get; private init; }

    /// <summary>How long it runs, every step's length added up.</summary>
    public TimeSpan Length => Steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Length);

    /// <summary>This pattern as one that yields to the alerts (<see cref="Yields"/>).</summary>
    public RumblePattern Yielding() => new([.. Steps]) { Yields = true };

    /// <summary>One step: both motors at the speeds given for <paramref name="length"/>.</summary>
    public static RumblePattern Once(ushort low, ushort high, TimeSpan length) => new(new RumbleStep(low, high, length));

    /// <summary>This pattern with every motor speed times <paramref name="share"/> (0 to 1), rounded, the timing kept.
    /// </summary>
    public RumblePattern Scaled(double share)
    {
        var kept = Math.Clamp(share, 0, 1);
        return new([.. Steps.Select(step => step with { Low = Scale(step.Low, kept), High = Scale(step.High, kept) })])
        {
            Yields = Yields,
        };
    }

    private static ushort Scale(ushort speed, double share) => (ushort)Math.Round(speed * share);
}

/// <summary>The mod's rumble cues (#915, #2288), in one place so the field and the "Hear the sounds" rows play the same
/// pattern. Every speed and length is the mod's own choice, <c>[NEEDS VERIFICATION]</c> by hand: whether each is felt,
/// and told apart from the others, on a real pad. The left motor is the low-frequency one and the right the
/// high-frequency one (<c>docs/raw-sources/xinput-set-state-2026-12-09.md</c>), so the two feel different.</summary>
public static class RumblePatterns
{
    /// <summary>The blocked bump's length (#915): a little longer than the thud so a pad's motor has time to spin up.
    /// </summary>
    public const int BumpMilliseconds = 120;

    /// <summary>The blocked bump's low-frequency (left) motor speed, of 65,535 (#915): under half strength. The
    /// high-frequency motor stays off.</summary>
    public const ushort BumpLowSpeed = 0x6000;

    /// <summary>A fall's pulse: one low thump.</summary>
    public static RumblePattern Fall { get; } = RumblePattern.Once(0x5000, 0, TimeSpan.FromMilliseconds(140));

    /// <summary>A high drop's pulse: two harder low thumps, so it is told from a fall without words.</summary>
    public static RumblePattern High { get; } = new(
        new RumbleStep(0x7000, 0, TimeSpan.FromMilliseconds(110)),
        new RumbleStep(0, 0, TimeSpan.FromMilliseconds(90)),
        new RumbleStep(0x7000, 0, TimeSpan.FromMilliseconds(110)));

    /// <summary>An open edge's pulse (no floor found below): a short buzz on the high-frequency motor alone, a
    /// different feel from the drops' thumps.</summary>
    public static RumblePattern Edge { get; } = RumblePattern.Once(0, 0x5000, TimeSpan.FromMilliseconds(100));

    /// <summary>The blocked bump's pulse (#915).</summary>
    public static RumblePattern Bump { get; } =
        RumblePattern.Once(BumpLowSpeed, 0, TimeSpan.FromMilliseconds(BumpMilliseconds));

    /// <summary>The beacon heartbeat's gap between beats far from its target, beyond the nearby list's radius
    /// (#2296): slow and calm, one beat to every second of the beep's slowest beeps.</summary>
    public const int HeartbeatFarMilliseconds = 2400;

    /// <summary>The heartbeat's gap within the nearby list's radius (#2296): twice as quick as far.</summary>
    public const int HeartbeatMidMilliseconds = 1200;

    /// <summary>The heartbeat's gap close to the target (#2296): twice as quick again, and still a beat with a clear
    /// gap after it, never a continuous buzz.</summary>
    public const int HeartbeatNearMilliseconds = 600;

    /// <summary>One beat of the beacon's heartbeat (#2296): a soft low pulse, softer than a drop's thump, that yields to
    /// the alerts (<see cref="RumblePattern.Yields"/>). Its distance is in its rate, never its strength: rhythm is the
    /// best told of a tacton's parameters (the research note's "Rumble round 2").</summary>
    public static RumblePattern Heartbeat { get; } =
        RumblePattern.Once(0x3000, 0, TimeSpan.FromMilliseconds(100)).Yielding();

    /// <summary>The heartbeat as a target nears, for "Hear the sounds" (#2296): two beats at the far rate, two at the mid
    /// and three at the near, about eight and a half seconds.</summary>
    public static RumblePattern HeartbeatDemo { get; } = Demo(
        (HeartbeatFarMilliseconds, 2), (HeartbeatMidMilliseconds, 2), (HeartbeatNearMilliseconds, 3));

    /// <summary>The pulse for a ledge of <paramref name="band"/>. The edge callouts say a drop once per approach, as it
    /// comes within their reach, so the pulse plays at that one distance and is not scaled by it; a pulse that grows as
    /// the player closes in would need its own repeats (#2288).</summary>
    public static RumblePattern ForLedge(LedgeBand band) => band switch
    {
        LedgeBand.High => High,
        LedgeBand.Open => Edge,
        _ => Fall,
    };

    // Beats of the heartbeat, each band's count, the bands one after another; each beat starts its own band's gap
    // before the next, as the beacon times them.
    private static RumblePattern Demo(params (int Gap, int Beats)[] bands)
    {
        var beat = Heartbeat.Steps[0];
        var steps = new List<RumbleStep>();
        int? before = null;
        foreach (var (gap, beats) in bands)
        {
            for (var i = 0; i < beats; i++)
            {
                if (before is { } last)
                {
                    steps.Add(new RumbleStep(0, 0, TimeSpan.FromMilliseconds(last) - beat.Length));
                }
                steps.Add(beat);
                before = gap;
            }
        }
        return new RumblePattern([.. steps]);
    }
}
