using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The beacon's distance as a heartbeat on the controller (#2296, testing): while the beacon beeps toward its
/// target, one soft beat (<see cref="RumblePatterns.Heartbeat"/>) at a rate set by the ground distance to that target,
/// slow far away and quicker near, beside the beep and never instead. The distance is in the rate, not the strength:
/// rhythm is the best told of a tacton's parameters, and three bands, each twice the last's rate, are steps a hand can
/// count (the research note's "Rumble round 2",
/// <c>docs/contributors/explanation/sound-vocabulary-scan-rumble-research.md</c>). How many steps a player can tell
/// apart on a stock pad is <c>[NEEDS VERIFICATION]</c> by hand (#2296). The beat yields to the drop pulses
/// (<see cref="RumblePattern.Yields"/>). The beacon calls it under its own gate; it keeps no lock of its own.</summary>
[FeatureSetting<SoundFeature>(SoundFeature.BeaconRumble)]
public sealed class BeaconHeartbeat
{
    /// <summary>The ground distance, in game units, within which the beat is quickest: ten steps
    /// (<see cref="Nearby.UnitsPerStep"/>), about a second and a half's run at the by-ear 700 units a second
    /// (<see cref="Beacon.ArrivalDistance"/>).</summary>
    public const double NearDistance = 10 * Nearby.UnitsPerStep;

    /// <summary>The ground distance within which the beat is at its middle rate: the nearby list's radius
    /// (<see cref="Nearby.Radius"/>), where the beep's own gap stops growing (<see cref="Beacon.IntervalMilliseconds"/>),
    /// so past it both are at their calmest.</summary>
    public const double MidDistance = Nearby.Radius;

    private readonly IPadRumble rumble;
    private long? lastAt;

    /// <summary>A heartbeat on <paramref name="rumble"/>, the beacon rumble's own output, behind its switch and the
    /// rumble switch.</summary>
    public BeaconHeartbeat(IPadRumble rumble)
    {
        ArgumentNullException.ThrowIfNull(rumble);
        this.rumble = rumble;
    }

    /// <summary>The gap between beat starts for a ground distance: <see cref="RumblePatterns.HeartbeatNearMilliseconds"/>
    /// within <see cref="NearDistance"/>, <see cref="RumblePatterns.HeartbeatMidMilliseconds"/> within
    /// <see cref="MidDistance"/>, <see cref="RumblePatterns.HeartbeatFarMilliseconds"/> beyond.</summary>
    public static long IntervalMilliseconds(double distance) => distance switch
    {
        <= NearDistance => RumblePatterns.HeartbeatNearMilliseconds,
        <= MidDistance => RumblePatterns.HeartbeatMidMilliseconds,
        _ => RumblePatterns.HeartbeatFarMilliseconds,
    };

    /// <summary>One step of guidance at <paramref name="now"/>, in milliseconds, the target <paramref name="distance"/>
    /// away: beats when its band's gap has passed since the last beat, measured at the band it is in now, so a nearer
    /// band quickens it at once.</summary>
    public void Guide(long now, double distance)
    {
        if (lastAt is { } last && now - last < IntervalMilliseconds(distance))
        {
            return;
        }
        lastAt = now;
        rumble.Play(RumblePatterns.Heartbeat);
    }

    /// <summary>Guidance stopped: no beat until the next <see cref="Guide"/>, which beats at once.</summary>
    public void Stop() => lastAt = null;
}
