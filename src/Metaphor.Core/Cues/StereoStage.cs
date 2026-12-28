namespace Metaphor.Core.Cues;

/// <summary>Where a spatial voice sounds from, for the HRTF (#834): <see cref="HrtfSet.Filter"/>'s bearing and
/// elevation, and the set to blend from.</summary>
internal readonly record struct HrtfAim(HrtfSet Set, double Bearing, double Elevation);

/// <summary>The mixer's mono-to-stereo shaping for held waves and samples (#903, #928, #1035): a mono low-pass
/// muffle/distance filter, then either smooth left/right gain glides with an optional head-shadow delay and far-ear
/// low-pass, or, given an <see cref="HrtfAim"/>, the HRTF (#834, <see cref="HrtfVoice"/>). Switching between the two
/// crossfades across one buffer. One per held voice, on <see cref="CuePlayer"/>'s thread.</summary>
/// <remarks>The head-shadow far ear (#1035) follows the idea in Unseen Desire 0.1.9 (heavenay.com/unseenDesire, Haru,
/// GPL-3.0 per its docs, source not published; 0.1.9 release notes, no code read; CREDITS.md).</remarks>
internal sealed class StereoStage
{
    /// <summary>Each ear's gain straight ahead with stereo panning, <see cref="CueWave.PanGains"/> at 0: the HRTF
    /// path's mono gain too, since the shipped filters have unit energy straight ahead (2026-12-04: match the level).
    /// </summary>
    public static readonly double CentreGain = CueWave.PanGains(0).Left;

    /// <summary>The HRTF path's fixed makeup gain, in dB (2026-12-04 maintainer decision on #834, option 2 of
    /// docs/findings/hrtf-level-by-direction.md): 3D audio is level-matched to the pan by energy yet reads quieter by
    /// ear, so it plays 2 dB louder in every direction. Applied once, in <see cref="Spatialise"/>; the stereo path is
    /// untouched. The mixer's soft limiter (<see cref="CueMixer.Limit"/>) bends any sum it pushes past the knee.
    /// </summary>
    public const double HrtfMakeupDecibels = 2;

    private static readonly double HrtfMakeupGain = Math.Pow(10, HrtfMakeupDecibels / 20);

    private const int HistoryMask = 63;
    private readonly double[] history = new double[HistoryMask + 1];
    private readonly float[] hrtfLeft = new float[CueMixer.FramesPerSlot];
    private readonly float[] hrtfRight = new float[CueMixer.FramesPerSlot];
    private int writeIndex;
    private double muffleFrom = 1;
    private double muffleTarget = 1;
    private double muffleState;
    private double left;
    private double right;
    private double targetLeft;
    private double targetRight;
    private double leftDelay;
    private double rightDelay;
    private double targetLeftDelay;
    private double targetRightDelay;
    private double leftCoeff = 1;
    private double rightCoeff = 1;
    private double targetLeftCoeff = 1;
    private double targetRightCoeff = 1;
    private double leftShadowState;
    private double rightShadowState;
    private bool shadowActive;
    private bool targetShadow;
    private bool stopping;
    private bool silent = true;
    private HrtfVoice? hrtf;
    private HrtfAim? aim;
    private HrtfAim lastAim;
    private bool hrtfOn;
    private double mono;
    private double targetMono;

    public bool Finished => stopping && silent;

    // Whether this buffer renders the HRTF, the stereo pan, or both while switching.
    private bool HrtfNeeded => hrtfOn || aim is not null;

    private bool StereoNeeded => !hrtfOn || aim is null;

    public void Target(
        double peak, double pan, bool muffled, double? cutoffHertz, bool headShadow, HrtfAim? hrtfAim = null)
    {
        var clampedPan = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var (panLeft, panRight) = headShadow
            ? CueWave.HeadShadowPanGains(clampedPan)
            : CueWave.PanGains(clampedPan);
        targetLeft = peak * panLeft;
        targetRight = peak * panRight;
        targetMono = peak * CentreGain;
        aim = hrtfAim;
        if (hrtfAim is { } given)
        {
            lastAim = given;
            hrtf ??= new HrtfVoice();
        }
        if (silent)
        {
            // Nothing is sounding to crossfade from: a new or silent voice starts on the path it is given.
            if (hrtfOn && hrtfAim is null)
            {
                hrtf!.Reset();
            }
            hrtfOn = hrtfAim is not null;
        }
        var cutoff = muffled ? CueWave.MuffleHertz : double.PositiveInfinity;
        if (cutoffHertz is { } hz && !double.IsNaN(hz))
        {
            cutoff = Math.Min(cutoff, hz);
        }
        muffleTarget = double.IsPositiveInfinity(cutoff) ? 1 : CueWave.LowPassCoefficient(cutoff);
        targetShadow = headShadow;
        if (headShadow)
        {
            var delay = CueWave.HeadShadowDelaySamples(clampedPan);
            var farCoeff = CueWave.LowPassCoefficient(CueWave.HeadShadowCutoffHertz(clampedPan));
            targetLeftDelay = clampedPan > 0 ? delay : 0;
            targetRightDelay = clampedPan < 0 ? delay : 0;
            targetLeftCoeff = clampedPan > 0 ? farCoeff : 1;
            targetRightCoeff = clampedPan < 0 ? farCoeff : 1;
            shadowActive = true;
        }
        else
        {
            targetLeftDelay = 0;
            targetRightDelay = 0;
            targetLeftCoeff = 1;
            targetRightCoeff = 1;
        }
        stopping = false;
    }

    public void FadeOut()
    {
        targetLeft = 0;
        targetRight = 0;
        targetMono = 0;
        stopping = true;
    }

    public void WriteSample(Span<short> buffer, int frame, int count, double rawWave)
    {
        var t = (frame + 1) / (double)count;
        var muffleCoeff = t >= 1 ? muffleTarget : muffleFrom + ((muffleTarget - muffleFrom) * t);
        var wave = CueWave.LowPass(rawWave, muffleCoeff, ref muffleState);
        if (HrtfNeeded)
        {
            hrtf!.Block[frame] = (float)(wave * (mono + ((targetMono - mono) * t)));
        }
        // The head shadow's delay line and filters keep running under the HRTF, so switching back reads fresh samples;
        // the HRTF then overwrites what they wrote.
        if (!StereoNeeded && !shadowActive)
        {
            return;
        }
        var gainLeft = left + ((targetLeft - left) * t);
        var gainRight = right + ((targetRight - right) * t);
        if (!shadowActive)
        {
            buffer[2 * frame] = (short)Math.Round(wave * gainLeft);
            buffer[(2 * frame) + 1] = (short)Math.Round(wave * gainRight);
            return;
        }
        history[writeIndex] = wave;
        var curLeftDelay = leftDelay + ((targetLeftDelay - leftDelay) * t);
        var curRightDelay = rightDelay + ((targetRightDelay - rightDelay) * t);
        var curLeftCoeff = leftCoeff + ((targetLeftCoeff - leftCoeff) * t);
        var curRightCoeff = rightCoeff + ((targetRightCoeff - rightCoeff) * t);
        var earLeft = CueWave.LowPass(Delayed(curLeftDelay), curLeftCoeff, ref leftShadowState);
        var earRight = CueWave.LowPass(Delayed(curRightDelay), curRightCoeff, ref rightShadowState);
        writeIndex = (writeIndex + 1) & HistoryMask;
        buffer[2 * frame] = (short)Math.Round(earLeft * gainLeft);
        buffer[(2 * frame) + 1] = (short)Math.Round(earRight * gainRight);
    }

    /// <summary>Finishes the buffer whose first <paramref name="count"/> frames <see cref="WriteSample"/> filled: the
    /// HRTF voice renders into it, crossfading with the stereo pan when the path has just switched.</summary>
    public void EndBuffer(Span<short> buffer, int count)
    {
        // A slot that fed the HRTF any sound leaves its filter tail and the later ear's delay still to play.
        var tail = HrtfNeeded && mono != 0;
        if (HrtfNeeded)
        {
            Spatialise(buffer, count);
        }
        muffleFrom = muffleTarget;
        left = targetLeft;
        right = targetRight;
        mono = targetMono;
        leftDelay = targetLeftDelay;
        rightDelay = targetRightDelay;
        leftCoeff = targetLeftCoeff;
        rightCoeff = targetRightCoeff;
        if (!targetShadow)
        {
            shadowActive = false;
            leftShadowState = 0;
            rightShadowState = 0;
            Array.Clear(history);
        }
        if (hrtfOn && aim is null)
        {
            hrtf!.Reset();
        }
        hrtfOn = aim is not null;
        silent = left == 0 && right == 0 && mono == 0 && !tail;
    }

    private void Spatialise(Span<short> buffer, int count)
    {
        var (set, bearing, elevation) = aim ?? lastAim;
        hrtf!.Render(set, bearing, elevation, count, hrtfLeft, hrtfRight);
        var switching = hrtfOn != (aim is not null);
        for (var n = 0; n < count; n++)
        {
            var outLeft = hrtfLeft[n] * HrtfMakeupGain;
            var outRight = hrtfRight[n] * HrtfMakeupGain;
            if (switching)
            {
                // Toward the HRTF when it has just come on, away from it when it has just gone off.
                var t = (n + 1) / (double)count;
                var weight = hrtfOn ? 1 - t : t;
                outLeft = (outLeft * weight) + (buffer[2 * n] * (1 - weight));
                outRight = (outRight * weight) + (buffer[(2 * n) + 1] * (1 - weight));
            }
            buffer[2 * n] = Clamped(outLeft);
            buffer[(2 * n) + 1] = Clamped(outRight);
        }
    }

    // Soft, not a hard clamp: with the makeup gain, the loudest cue at the head's loudest direction passes full scale,
    // and a clamp would flatten its peaks. Linear below the mixer's knee, so quieter voices are untouched.
    private static short Clamped(double sample) =>
        CueMixer.Limit((int)Math.Clamp(Math.Round(sample), int.MinValue / 2, int.MaxValue / 2));

    private double Delayed(double samplesBack)
    {
        if (samplesBack <= 0)
        {
            return history[writeIndex];
        }
        var clamped = Math.Min(samplesBack, HistoryMask - 1);
        var whole = (int)clamped;
        var frac = clamped - whole;
        var a = history[(writeIndex - whole) & HistoryMask];
        var b = history[(writeIndex - whole - 1) & HistoryMask];
        return a + ((b - a) * frac);
    }
}
