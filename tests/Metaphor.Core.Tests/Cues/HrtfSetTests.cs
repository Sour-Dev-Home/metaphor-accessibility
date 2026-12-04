using Metaphor.Core.Cues;
using Metaphor.HrtfData;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The HRTF data and its maths (#834, ADR 0032): the shipped MIT KEMAR set, its blending, the direct
/// convolution against a scalar reference, and the generator's minimum-phase split.</summary>
[Trait("Category", "Unit")]
public sealed class HrtfSetTests
{
    private static readonly HrtfSet Shipped = HrtfSet.LoadShipped();

    [Fact]
    public void TheShippedSetHoldsEveryMeasuredDirection()
    {
        // 710 directions from -40° to +90° (docs/raw-sources/hrtf-dataset-licences-2026-12-03.md).
        Assert.Equal(710, Shipped.Count);
        Assert.Equal(-40, Shipped.LowestElevation);
    }

    [Fact]
    public void StraightAheadHasUnitEnergyInEachEar()
    {
        var (left, right, _) = Filter(0, 0);
        Assert.Equal(1, Energy(left), 3);
        Assert.Equal(1, Energy(right), 3);
    }

    [Fact]
    public void ASourceOnTheLeftReachesTheLeftEarFirstAndLouder()
    {
        var (left, right, itd) = Filter(Math.PI / 2, 0);
        // A head about 18 cm across delays the far ear by roughly 0.6 to 0.7 ms: 26 to 31 samples at 44.1 kHz.
        Assert.InRange(itd, 20, 40);
        Assert.True(Energy(left) > 4 * Energy(right));

        var (mirrorLeft, mirrorRight, mirrorItd) = Filter(-Math.PI / 2, 0);
        Assert.Equal(-itd, mirrorItd, 3);
        AssertClose(left, mirrorRight);
        AssertClose(right, mirrorLeft);
    }

    [Fact]
    public void ADirectionBetweenMeasuredOnesBlendsItsNeighbours()
    {
        // At 0° elevation the azimuths are 5° apart: 2.5° right is the mean of 0° and 5° right.
        var (aheadLeft, _, aheadItd) = Filter(0, 0);
        var (fiveLeft, _, fiveItd) = Filter(-5 * Math.PI / 180, 0);
        var (halfLeft, _, halfItd) = Filter(-2.5 * Math.PI / 180, 0);
        Assert.Equal((aheadItd + fiveItd) / 2, halfItd, 4);
        for (var k = 0; k < HrtfSet.Taps; k++)
        {
            Assert.Equal((aheadLeft[k] + fiveLeft[k]) / 2, halfLeft[k], 4);
        }
        // Below the lowest ring, the lowest ring is used.
        AssertClose(Filter(0, -40 * Math.PI / 180).Left, Filter(0, -1.5).Left);
    }

    [Fact]
    public void HeightBlendsTheRingsAndOverheadIsOneDirectionFromAnyBearing()
    {
        // Rings at 0° and 10°: 5° up is their mean; straight up has one measured direction, whatever the bearing.
        var (low, _, lowItd) = Filter(0, 0);
        var (high, _, highItd) = Filter(0, 10 * Math.PI / 180);
        var (half, _, halfItd) = Filter(0, 5 * Math.PI / 180);
        Assert.Equal((lowItd + highItd) / 2, halfItd, 4);
        AssertClose([.. low.Zip(high, (a, b) => (a + b) / 2)], half);
        AssertClose(Filter(0, Math.PI / 2).Left, Filter(2.5, Math.PI / 2).Left);
        AssertClose(Filter(0, Math.PI / 2).Left, Filter(1, 2).Left);
    }

    [Fact]
    public void ABearingJustRightOfBehindBlendsAcrossTheWrapToAhead()
    {
        // 357.5° clockwise, between the measured 355° and 0° (360°): their mean.
        var (at355, _, itd355) = Filter(5 * Math.PI / 180, 0);
        var (at0, _, itd0) = Filter(0, 0);
        var (between, _, betweenItd) = Filter(2.5 * Math.PI / 180, 0);
        Assert.Equal((itd355 + itd0) / 2, betweenItd, 4);
        AssertClose([.. at355.Zip(at0, (a, b) => (a + b) / 2)], between);
    }

    [Fact]
    public void TheConvolutionMatchesAScalarReference()
    {
        var random = new Random(834);
        const int count = 300;
        var input = Enumerable.Range(0, count + HrtfSet.Taps - 1).Select(_ => (float)(random.NextDouble() - 0.5))
            .ToArray();
        var filterLeft = Enumerable.Range(0, HrtfSet.Taps).Select(_ => (float)(random.NextDouble() - 0.5)).ToArray();
        var filterRight = Enumerable.Range(0, HrtfSet.Taps).Select(_ => (float)(random.NextDouble() - 0.5)).ToArray();
        var left = new float[count];
        var right = new float[count];

        HrtfConvolution.Convolve(input, [.. filterLeft.Reverse()], [.. filterRight.Reverse()], left, right);

        for (var n = 0; n < count; n++)
        {
            double expectLeft = 0;
            double expectRight = 0;
            for (var k = 0; k < HrtfSet.Taps; k++)
            {
                expectLeft += filterLeft[k] * (double)input[n + HrtfSet.Taps - 1 - k];
                expectRight += filterRight[k] * (double)input[n + HrtfSet.Taps - 1 - k];
            }
            Assert.Equal(expectLeft, left[n], 4);
            Assert.Equal(expectRight, right[n], 4);
        }
    }

    [Fact]
    public void TheGeneratorSplitsADelayedResponseIntoAMinimumPhaseFilterAndItsOnset()
    {
        // 1 − 0.5 z⁻¹ is minimum phase (its zero at 0.5); delayed by 7 samples it is the same filter plus an onset.
        var response = new double[HrtfSet.Taps];
        response[7] = 1;
        response[8] = -0.5;

        var filter = MinimumPhase.Of(response);

        Assert.Equal(1, filter[0], 3);
        Assert.Equal(-0.5, filter[1], 3);
        Assert.All(filter.Skip(2), tap => Assert.Equal(0, tap, 3));
        Assert.Equal(7, MinimumPhase.Onset(response, filter, 64), 2);
    }

    [Fact]
    public void TheGeneratorMakesAMaximumPhaseResponseMinimumPhaseWithTheSameEnergy()
    {
        // −0.5 + z⁻¹ has its zero at 2, outside the unit circle: its minimum-phase twin is 1 − 0.5 z⁻¹.
        var response = new double[HrtfSet.Taps];
        response[0] = -0.5;
        response[1] = 1;

        var filter = MinimumPhase.Of(response);

        Assert.Equal(1, filter[0], 3);
        Assert.Equal(-0.5, filter[1], 3);
        Assert.Equal(response.Sum(x => x * x), filter.Sum(x => x * x), 3);
    }

    private static (float[] Left, float[] Right, double Itd) Filter(double bearing, double elevation)
    {
        var left = new float[HrtfSet.Taps];
        var right = new float[HrtfSet.Taps];
        var itd = Shipped.Filter(bearing, elevation, left, right);
        return (left, right, itd);
    }

    private static double Energy(float[] filter) => filter.Sum(x => (double)x * x);

    private static void AssertClose(float[] expected, float[] actual)
    {
        for (var k = 0; k < expected.Length; k++)
        {
            Assert.Equal(expected[k], actual[k], 4);
        }
    }
}
