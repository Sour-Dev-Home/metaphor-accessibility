namespace Metaphor.Core.Menus;

/// <summary>What the field frame hook calls on <see cref="SettingsFieldPause"/>: a port the recording decorates
/// (#1872).</summary>
public interface ISettingsFieldPause
{
    /// <inheritdoc cref="SettingsFieldPause.FieldFrame"/>
    void FieldFrame(Action<double, bool> setRate);

    /// <inheritdoc cref="SettingsFieldPause.CrowdStepSeconds"/>
    double CrowdStepSeconds(double seconds);
}

/// <summary>Pauses the field while the mod's settings menu is open in free roam (#955), so enemies can't reach a player
/// who is busy in the menu. The idea is Arcana's, the Persona 3 Reload accessibility mod, whose 0.5.0 settings menu
/// pauses the game while exploring, as its players reported it on the audiogames.net forum (2026-11-14 to 2026-11-24):
/// <c>ChipsAhoiMcCoy/arcana</c>, Zlib licence (CREDITS.md), no commit pinned. Idea only, no code seen or taken.
/// <para>The pause is the field's scene-speed slot 4, which no readable game code writes, set to a rate of 0.0 through
/// the game's own setter <c>0x5e6a50(slot, rate, 1)</c>; 1.0 puts it back. A slot at 0.0 zeroes the time the field
/// frame hands the enemy update (docs/findings/field-pause-byte-setter-and-free-slot-static.md, game build 548ddc95…,
/// Steam 18330018). The hook layer calls <see cref="FieldFrame"/> at the start of each field idle frame, on the game's
/// own thread, before the frame reads the rate.</para>
/// <para>The passers-by walk on a navigation crowd the slot doesn't reach (#1483), so the crowd's step asks
/// <see cref="CrowdStepSeconds"/> how much time to run on (docs/findings/field-crowd-step-moves-passers-by-static.md).
/// </para></summary>
/// <param name="wanted">Whether the field should be paused now: the setting on, the menu open and the player in free
/// roam. Read once per field frame.</param>
/// <param name="log">Where the pause says what it did (#1446): <c>field pause: on slot=4</c> as it first stops the field,
/// <c>field pause: off</c> as it puts the rate back; once each, not per frame. The setter is unforced while paused, so a
/// re-assert is the game's own check and has no line of its own.</param>
public sealed class SettingsFieldPause(Func<bool> wanted, Action<string>? log = null) : ISettingsFieldPause
{
    /// <summary>The scene-speed slot the mod uses: the one no readable game code writes.</summary>
    public const int Slot = 4;

    /// <summary>The rate that pauses the field.</summary>
    public const float Stopped = 0f;

    /// <summary>The rate that leaves the field at normal speed.</summary>
    public const float Normal = 1f;

    /// <summary>How many crowd steps one paused field frame holds. One frame should step the crowd once
    /// [NEEDS VERIFICATION], so a run of paused frames holds them all; when the field frame stops coming (a battle, a
    /// scene, a map change, its hook failing), the crowd goes on by itself after this many steps, half a second at 60
    /// frames a second.</summary>
    public const int CrowdStepsPerFrame = 30;

    // The crowd steps the last paused field frame still holds, and how many were held in this pause. The thread the
    // game steps the crowd on isn't known to be the field frame's, so both are changed only by interlocked calls.
    private int crowdSteps;
    private int crowdStepsHeld;

    /// <summary>Whether the mod last set the slot to <see cref="Stopped"/> and hasn't yet put it back.</summary>
    public bool Paused { get; private set; }

    /// <summary>One field frame. <paramref name="setRate"/> is the setter's call for slot 4: the rate as
    /// <see cref="InLowHalf"/> encodes it for <c>xmm1</c>, and the force flag. While <c>wanted</c> says so it sets
    /// <see cref="Stopped"/>: forced on the first frame, then unforced on every later one. Unforced, the setter returns
    /// without writing or pushing when the slot already holds the rate (<c>test sil,sil</c>, then
    /// <c>vucomiss xmm7,[slot+0xc]</c>, and the <c>je</c> at <c>0x5e6ac3</c> to its epilogue at <c>0x5e6c83</c>,
    /// read as below, with <c>0x5e6c80</c>–<c>0x5e6c9a</c>), so a reset
    /// of every slot from code the mod can't read is undone a frame later, and an unchanged slot costs nothing: the
    /// finding's "read slot 4 each frame and call again if it isn't 0.0", done by the game's own check. Otherwise, if
    /// it paused, it puts back <see cref="Normal"/> once, forced. Whatever stopped the pause (the menu closed, the
    /// setting turned off, free roam ended for a battle or a scene change, a field frame back after one of those)
    /// restores it on the first field frame after. A read of <c>wanted</c> that throws restores it too, then reaches
    /// the caller; a restore that throws is tried again next frame.</summary>
    public void FieldFrame(Action<double, bool> setRate)
    {
        ArgumentNullException.ThrowIfNull(setRate);
        var pause = false;
        try
        {
            pause = wanted();
        }
        finally
        {
            if (pause)
            {
                var first = !Paused;
                setRate(InLowHalf(Stopped), first);
                Paused = true;
                Interlocked.Exchange(ref crowdSteps, CrowdStepsPerFrame);
                if (first)
                {
                    log?.Invoke("field pause: on slot=" + Slot.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            else if (Paused)
            {
                // The crowd first, so a restore that throws can't keep it.
                Interlocked.Exchange(ref crowdSteps, 0);
                setRate(InLowHalf(Normal), true);
                Paused = false;
                log?.Invoke("field pause: off");
                if (Interlocked.Exchange(ref crowdStepsHeld, 0) is > 0 and var held)
                {
                    log?.Invoke("field pause: crowd steps held=" +
                        held.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }
    }

    /// <summary>The time for one step of the game's navigation crowd (#1483): 0 while the field is paused, so nobody in
    /// it moves, else <paramref name="seconds"/> untouched. Each paused field frame holds the next
    /// <see cref="CrowdStepsPerFrame"/> steps and any other ends that, so the hold needs no undoing: it lapses unless
    /// the field frame keeps renewing it. It reads nothing but that count, so any thread may ask.</summary>
    /// <param name="seconds">The step's time as it came in <c>xmm1</c>, a float in the low half
    /// (<see cref="InLowHalf"/>).</param>
    public double CrowdStepSeconds(double seconds) => HoldCrowdStep() ? InLowHalf(Stopped) : seconds;

    private bool HoldCrowdStep()
    {
        var left = Volatile.Read(ref crowdSteps);
        while (left > 0)
        {
            var seen = Interlocked.CompareExchange(ref crowdSteps, left - 1, left);
            if (seen == left)
            {
                Interlocked.Increment(ref crowdStepsHeld);
                return true;
            }
            left = seen;
        }
        return false;
    }

    /// <summary>A rate as the setter takes it: a float in <c>xmm1</c>'s low 32 bits. The hook layer passes values
    /// pointer-sized or as <c>double</c> (architecture rule 9), so this is a double whose low half holds the float's
    /// bits and whose high half is zero. The setter uses only the low half: <c>vcomiss xmm1</c> against 1.0, then
    /// <c>vmovss [slot+0xc],xmm7</c> after <c>vmovaps xmm7,xmm1</c> (its bytes at <c>0x5e6a50</c>–<c>0x5e6ad0</c>, read
    /// with <c>Metaphor.SignatureCheck --bytes</c> on 2026-12-03, this build), the same way the hook shapes pass a float
    /// through as a double (#750).</summary>
    public static double InLowHalf(float rate) =>
        BitConverter.Int64BitsToDouble(BitConverter.SingleToInt32Bits(rate) & 0xFFFF_FFFFL);
}
