using System.Numerics;
using System.Runtime.InteropServices;

namespace Metaphor.Core.Cues;

/// <summary>Direct convolution of a mono block with a pair of ear filters (#834, ADR 0032), vectorised with
/// <see cref="Vector{T}"/>.</summary>
public static class HrtfConvolution
{
    /// <summary>Convolves: <c>left[n] = Σ filter[k]·input[n + Taps − 1 − k]</c>, and the same for the right. The
    /// filters come reversed (<paramref name="reversedLeft"/>[k] is tap <c>Taps − 1 − k</c>), and
    /// <paramref name="input"/> holds the <see cref="HrtfSet.Taps"/> − 1 samples before the block, then the block.
    /// </summary>
    public static void Convolve(
        ReadOnlySpan<float> input, ReadOnlySpan<float> reversedLeft, ReadOnlySpan<float> reversedRight,
        Span<float> left, Span<float> right)
    {
        const int taps = HrtfSet.Taps;
        if (reversedLeft.Length != taps || reversedRight.Length != taps || right.Length != left.Length ||
            input.Length < left.Length + taps - 1)
        {
            throw new ArgumentException("the spans don't fit the filter length");
        }
        // A vector of outputs at a time: each tap, broadcast, multiplies the input window that lines up with it, so
        // both ears share each load and no sum crosses a vector's lanes.
        var width = Vector<float>.Count;
        var whole = left.Length - (left.Length % width);
        ref var start = ref MemoryMarshal.GetReference(input);
        for (var n = 0; n < whole; n += width)
        {
            var sumLeft = Vector<float>.Zero;
            var sumRight = Vector<float>.Zero;
            for (var m = 0; m < taps; m++)
            {
                var window = Vector.LoadUnsafe(ref start, (nuint)(n + m));
                sumLeft += window * reversedLeft[m];
                sumRight += window * reversedRight[m];
            }
            sumLeft.CopyTo(left[n..]);
            sumRight.CopyTo(right[n..]);
        }
        for (var n = whole; n < left.Length; n++)
        {
            var outLeft = 0f;
            var outRight = 0f;
            for (var m = 0; m < taps; m++)
            {
                outLeft += input[n + m] * reversedLeft[m];
                outRight += input[n + m] * reversedRight[m];
            }
            left[n] = outLeft;
            right[n] = outRight;
        }
    }
}

/// <summary>One held voice rendered through the HRTF (#834, ADR 0032): every mixer slot (20 ms) it takes the filters
/// blended for the voice's direction, convolves the block with them, and delays the later ear by the interaural delay.
/// When the direction changed since the last slot, the block is rendered with both the old and the new filters and
/// crossfaded across the slot, and the delay glides, so a moving source never clicks. Runs on
/// <see cref="CuePlayer"/>'s thread only.</summary>
internal sealed class HrtfVoice
{
    private const int Taps = HrtfSet.Taps;
    private const int DelayMask = 63;

    private readonly float[] input = new float[Taps - 1 + CueMixer.FramesPerSlot];
    private readonly float[] left = new float[Taps];
    private readonly float[] right = new float[Taps];
    private readonly float[] nextLeft = new float[Taps];
    private readonly float[] nextRight = new float[Taps];
    private readonly float[] oldOutLeft = new float[CueMixer.FramesPerSlot];
    private readonly float[] oldOutRight = new float[CueMixer.FramesPerSlot];
    private readonly float[] newOutLeft = new float[CueMixer.FramesPerSlot];
    private readonly float[] newOutRight = new float[CueMixer.FramesPerSlot];
    private readonly float[] delayLeft = new float[DelayMask + 1];
    private readonly float[] delayRight = new float[DelayMask + 1];
    private int delayIndex;
    private double itd;
    private (double Bearing, double Elevation)? direction;

    /// <summary>Where the slot's mono samples go, from its first frame, before <see cref="Render"/>.</summary>
    public Span<float> Block => input.AsSpan(Taps - 1);

    /// <summary>Forgets the filters, the delay and the history, so the next render starts from silence.</summary>
    public void Reset()
    {
        Array.Clear(input);
        Array.Clear(delayLeft);
        Array.Clear(delayRight);
        direction = null;
    }

    /// <summary>Renders the first <paramref name="count"/> samples of <see cref="Block"/> for a source at
    /// <paramref name="bearing"/> and <paramref name="elevation"/> (<see cref="HrtfSet.Filter"/>) into
    /// <paramref name="outLeft"/> and <paramref name="outRight"/>.</summary>
    public void Render(
        HrtfSet set, double bearing, double elevation, int count, Span<float> outLeft, Span<float> outRight)
    {
        var fromItd = itd;
        var moving = false;
        if (direction != (bearing, elevation))
        {
            var toItd = set.Filter(bearing, elevation, nextLeft, nextRight);
            nextLeft.AsSpan().Reverse();
            nextRight.AsSpan().Reverse();
            if (direction is null)
            {
                nextLeft.CopyTo(left, 0);
                nextRight.CopyTo(right, 0);
                fromItd = toItd;
            }
            else
            {
                moving = true;
            }
            itd = toItd;
            direction = (bearing, elevation);
        }
        var window = input.AsSpan(0, count + Taps - 1);
        HrtfConvolution.Convolve(window, left, right, oldOutLeft.AsSpan(0, count), oldOutRight.AsSpan(0, count));
        if (moving)
        {
            HrtfConvolution.Convolve(window, nextLeft, nextRight, newOutLeft.AsSpan(0, count),
                newOutRight.AsSpan(0, count));
        }
        for (var n = 0; n < count; n++)
        {
            var t = (n + 1) / (double)count;
            var sampleLeft = (double)oldOutLeft[n];
            var sampleRight = (double)oldOutRight[n];
            if (moving)
            {
                sampleLeft += (newOutLeft[n] - sampleLeft) * t;
                sampleRight += (newOutRight[n] - sampleRight) * t;
            }
            // A positive delay is the right ear's lag; a negative one the left's.
            var delay = fromItd + ((itd - fromItd) * t);
            delayLeft[delayIndex] = (float)sampleLeft;
            delayRight[delayIndex] = (float)sampleRight;
            outLeft[n] = (float)Delayed(delayLeft, Math.Max(0, -delay));
            outRight[n] = (float)Delayed(delayRight, Math.Max(0, delay));
            delayIndex = (delayIndex + 1) & DelayMask;
        }
        if (moving)
        {
            nextLeft.CopyTo(left, 0);
            nextRight.CopyTo(right, 0);
        }
        // Keep the last Taps - 1 samples as the next block's history.
        input.AsSpan(count, Taps - 1).CopyTo(input);
    }

    private double Delayed(float[] line, double samplesBack)
    {
        var clamped = Math.Min(samplesBack, DelayMask - 1);
        var whole = (int)clamped;
        var frac = clamped - whole;
        var a = line[(delayIndex - whole) & DelayMask];
        var b = line[(delayIndex - whole - 1) & DelayMask];
        return a + ((b - a) * frac);
    }
}
