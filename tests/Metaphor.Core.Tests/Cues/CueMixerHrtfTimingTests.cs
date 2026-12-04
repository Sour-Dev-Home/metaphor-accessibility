using Metaphor.Core.Cues;
using Xunit.Abstractions;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The wall-clock cost of the HRTF path (#834, #1490). Category Timing runs only in the slow stage
/// (<c>scripts/check.sh slow</c>, which reports and does not gate a merge), because a clock bound is flaky on a loaded
/// shared runner. The fast suite guards the same path without a clock, in
/// <see cref="CueMixerHrtfTests.AMovingVoiceAddsNoPerSampleAllocationToASlot"/>.</summary>
[Trait("Category", "Timing")]
public sealed class CueMixerHrtfTimingTests(ITestOutputHelper output)
{
    [Fact]
    public void AMovingVoiceCostsWellUnderItsShareOfASlot()
    {
        var logged = new List<string>();
        var spatial = CueMixerHrtfTests.Measure(new HeldTone(1000, 0, 100, Hrtf: true), logged).MillisecondsPerSlot;
        var panned = CueMixerHrtfTests.Measure(new HeldTone(1000, 0, 100), logged).MillisecondsPerSlot;
        var added = Math.Max(0, spatial - panned);
        output.WriteLine($"one moving voice: {spatial:F3} ms per 20 ms slot, {added:F3} ms of it the HRTF; 14 such " +
            $"voices: {Share(spatial):F1}% of a core, {Share(added):F1}% for the HRTF alone");
        // The budget: all fourteen voices moving still render a slot inside its 20 ms. A Release build on the
        // maintainer's PC takes about a tenth of that (0.16 ms a voice, 2026-12-04); the bound leaves room for a Debug
        // build on a busy machine.
        Assert.InRange(spatial, 0, 20.0 / 14);
    }

    private static double Share(double millisecondsPerSlot) => 14 * millisecondsPerSlot / 20 * 100;
}
