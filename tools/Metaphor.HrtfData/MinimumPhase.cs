using System.Numerics;

namespace Metaphor.HrtfData;

/// <summary>Splits a head-related impulse response into a minimum-phase filter and an onset delay (#834, ADR 0032):
/// the minimum-phase version by folding the real cepstrum, as Cheng and Wakefield describe
/// (docs/raw-sources/hrtf-convolution-and-interpolation-2026-12-03.md, section 2), and the delay as the lag at which the
/// response best matches that filter.</summary>
public static class MinimumPhase
{
    /// <summary>The transform length: far longer than a 128-tap response, so the folded cepstrum barely aliases.</summary>
    public const int FftLength = 4096;

    // The smallest magnitude taken into the logarithm, against a spectral zero.
    private const double MagnitudeFloor = 1e-9;

    /// <summary>The minimum-phase filter with <paramref name="response"/>'s magnitude response, as long as it.</summary>
    public static double[] Of(ReadOnlySpan<double> response)
    {
        var spectrum = new Complex[FftLength];
        for (var i = 0; i < response.Length; i++)
        {
            spectrum[i] = response[i];
        }
        Fft.Transform(spectrum, inverse: false);
        for (var i = 0; i < FftLength; i++)
        {
            spectrum[i] = Math.Log(Math.Max(spectrum[i].Magnitude, MagnitudeFloor));
        }
        Fft.Transform(spectrum, inverse: true);
        // Fold the real cepstrum: keep c[0] and c[N/2], double the positive quefrencies, drop the negative ones.
        for (var i = 1; i < FftLength / 2; i++)
        {
            spectrum[i] = 2 * spectrum[i].Real;
        }
        spectrum[0] = spectrum[0].Real;
        spectrum[FftLength / 2] = spectrum[FftLength / 2].Real;
        for (var i = (FftLength / 2) + 1; i < FftLength; i++)
        {
            spectrum[i] = 0;
        }
        Fft.Transform(spectrum, inverse: false);
        for (var i = 0; i < FftLength; i++)
        {
            spectrum[i] = Complex.Exp(spectrum[i]);
        }
        Fft.Transform(spectrum, inverse: true);
        var filter = new double[response.Length];
        for (var i = 0; i < filter.Length; i++)
        {
            filter[i] = spectrum[i].Real;
        }
        return filter;
    }

    /// <summary>How many samples <paramref name="response"/> lags <paramref name="minimumPhase"/>: the lag, 0 up to
    /// <paramref name="maxLag"/>, of their greatest cross-correlation, refined between samples by a parabola through
    /// it and its neighbours.</summary>
    public static double Onset(ReadOnlySpan<double> response, ReadOnlySpan<double> minimumPhase, int maxLag)
    {
        var scores = new double[maxLag + 1];
        var best = 0;
        for (var lag = 0; lag <= maxLag; lag++)
        {
            var sum = 0.0;
            for (var i = 0; i + lag < response.Length && i < minimumPhase.Length; i++)
            {
                sum += response[i + lag] * minimumPhase[i];
            }
            scores[lag] = sum;
            if (sum > scores[best])
            {
                best = lag;
            }
        }
        if (best == 0 || best == maxLag)
        {
            return best;
        }
        var (before, at, after) = (scores[best - 1], scores[best], scores[best + 1]);
        var bend = before - (2 * at) + after;
        return bend >= 0 ? best : best + (0.5 * (before - after) / bend);
    }
}

/// <summary>An iterative radix-2 complex FFT, enough for the generator's cepstra. Written here from the textbook
/// Cooley-Tukey decimation in time; .NET has none built in.</summary>
public static class Fft
{
    /// <summary>Transforms <paramref name="data"/> in place, its length a power of two; the inverse divides by the
    /// length.</summary>
    public static void Transform(Complex[] data, bool inverse)
    {
        ArgumentNullException.ThrowIfNull(data);
        var n = data.Length;
        if (n == 0 || (n & (n - 1)) != 0)
        {
            throw new ArgumentException("the length must be a power of two", nameof(data));
        }
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }
            j ^= bit;
            if (i < j)
            {
                (data[i], data[j]) = (data[j], data[i]);
            }
        }
        var sign = inverse ? 1 : -1;
        for (var size = 2; size <= n; size <<= 1)
        {
            var step = Complex.FromPolarCoordinates(1, sign * 2 * Math.PI / size);
            for (var start = 0; start < n; start += size)
            {
                Complex w = 1;
                for (var k = 0; k < size / 2; k++)
                {
                    var even = data[start + k];
                    var odd = data[start + k + (size / 2)] * w;
                    data[start + k] = even + odd;
                    data[start + k + (size / 2)] = even - odd;
                    w *= step;
                }
            }
        }
        if (inverse)
        {
            for (var i = 0; i < n; i++)
            {
                data[i] /= n;
            }
        }
    }
}
