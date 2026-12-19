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

    /// <summary>One step: both motors at the speeds given for <paramref name="length"/>.</summary>
    public static RumblePattern Once(ushort low, ushort high, TimeSpan length) => new(new RumbleStep(low, high, length));

    /// <summary>This pattern with every motor speed times <paramref name="share"/> (0 to 1), rounded, the timing kept.
    /// </summary>
    public RumblePattern Scaled(double share)
    {
        var kept = Math.Clamp(share, 0, 1);
        return new([.. Steps.Select(step => step with { Low = Scale(step.Low, kept), High = Scale(step.High, kept) })]);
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

    /// <summary>Within this of a drop, across the ground, its pulse is at full strength (one of the side paths'
    /// steps).</summary>
    public const float NearUnits = 100;

    /// <summary>The share of full strength a drop's pulse keeps at the edge callouts' reach, the farthest it is told
    /// from.</summary>
    public const double FarShare = 0.6;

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

    /// <summary>The pulse for a ledge of <paramref name="band"/> <paramref name="distance"/> away across the ground,
    /// told from as far as <paramref name="reach"/>: full strength within <see cref="NearUnits"/>, down to
    /// <see cref="FarShare"/> of it at <paramref name="reach"/>, so a nearer drop is felt harder.</summary>
    public static RumblePattern ForLedge(LedgeBand band, float distance, float reach)
    {
        var pattern = band switch
        {
            LedgeBand.High => High,
            LedgeBand.Open => Edge,
            _ => Fall,
        };
        return pattern.Scaled(Nearness(distance, reach));
    }

    /// <summary>The share of full strength at <paramref name="distance"/>: 1 within <see cref="NearUnits"/>, falling
    /// in a line to <see cref="FarShare"/> at <paramref name="reach"/> and beyond.</summary>
    public static double Nearness(float distance, float reach)
    {
        if (reach <= NearUnits || distance <= NearUnits)
        {
            return 1;
        }
        var past = Math.Clamp((distance - NearUnits) / (reach - NearUnits), 0, 1);
        return 1 - ((1 - FarShare) * past);
    }
}
