namespace Metaphor.Core.Cues;

/// <summary>The mixer's mono-to-stereo shaping for held waves and samples (#903, #928, #1035): a mono low-pass
/// muffle/distance filter, smooth left/right gain glides, and an optional head-shadow delay and far-ear low-pass. One
/// per held voice, on <see cref="CuePlayer"/>'s thread.</summary>
/// <remarks>The head-shadow far ear (#1035) follows the idea in Unseen Desire 0.1.9 (heavenay.com/unseenDesire, Haru,
/// GPL-3.0 per its docs, source not published; 0.1.9 release notes, no code read; CREDITS.md).</remarks>
internal sealed class StereoStage
{
    private const int HistoryMask = 63;
    private readonly double[] history = new double[HistoryMask + 1];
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

    public bool Finished => stopping && silent;

    public void Target(double peak, double pan, bool muffled, double? cutoffHertz, bool headShadow)
    {
        var clampedPan = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var (panLeft, panRight) = headShadow
            ? CueWave.HeadShadowPanGains(clampedPan)
            : CueWave.PanGains(clampedPan);
        targetLeft = peak * panLeft;
        targetRight = peak * panRight;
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
        stopping = true;
    }

    public void WriteSample(Span<short> buffer, int frame, int count, double rawWave)
    {
        var t = (frame + 1) / (double)count;
        var muffleCoeff = t >= 1 ? muffleTarget : muffleFrom + ((muffleTarget - muffleFrom) * t);
        var wave = CueWave.LowPass(rawWave, muffleCoeff, ref muffleState);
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

    public void EndBuffer()
    {
        muffleFrom = muffleTarget;
        left = targetLeft;
        right = targetRight;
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
        silent = left == 0 && right == 0;
    }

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
