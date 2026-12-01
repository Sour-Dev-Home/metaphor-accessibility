using Metaphor.Core.Cues;
using Metaphor.Features.Battle;

namespace Metaphor.NavSounds;

/// <summary>Each enemy slot's hit sound (#855, ADR 0030), played before a number-only hit with
/// <c>speech.battleHitSlotSounds</c> on. Slot n is n quick sine pips on its own note, the notes climbing an A major
/// pentatonic from the enemy hit cue's A5, so a slot is told by its count and its pitch, never by a side. Sine like the
/// enemy hit cue they stand in for, and level-matched to it by RMS (<c>HitSlotSoundsTests</c>): the gaps are made up
/// by a higher peak.</summary>
public static class HitSlotRecipes
{
    /// <summary>How long each pip sounds.</summary>
    public const int PipMilliseconds = 30;

    /// <summary>The silence between pips: long enough to count them, short enough that six end well before the next
    /// hit's number.</summary>
    public const int GapMilliseconds = 15;

    // The enemy hit cue's own peak (CueWave.MaxPeak), which a gapless pip would match.
    private const double HitPeak = CueWave.MaxPeak;

    // A5, B5, C#6, E6, F#6, A6: the pentatonic has no two notes a semitone apart, so neighbouring slots stay distinct.
    private static readonly double[] Hertz = [880, 987.767, 1108.731, 1318.510, 1479.978, 1760];

    /// <summary>The length of slot <paramref name="index"/>'s sound (from 0).</summary>
    public static int Milliseconds(int index) => ((index + 1) * PipMilliseconds) + (index * GapMilliseconds);

    /// <summary>Slot <paramref name="index"/>'s peak: the hit cue's, raised by the square root of how much of the sound
    /// is silent, so the same energy spreads over its length.</summary>
    public static double Peak(int index) =>
        HitPeak * Math.Sqrt(Milliseconds(index) / (double)((index + 1) * PipMilliseconds));

    /// <summary>Slot <paramref name="index"/>'s recipe (from 0).</summary>
    public static Recipe For(int index) => new(
        PlacedHitCue.FileName(index), Peak(index),
        () => Synth.NotesWithGain(Steps(index), Peak(index)));

    private static IEnumerable<ToneStep> Steps(int index)
    {
        for (var pip = 0; pip <= index; pip++)
        {
            if (pip > 0)
            {
                yield return new ToneStep(0, GapMilliseconds);
            }
            yield return new ToneStep(Hertz[index], PipMilliseconds);
        }
    }

    /// <summary>Every slot's recipe, the first slot first.</summary>
    public static IReadOnlyList<Recipe> All { get; } = [.. Enumerable.Range(0, PlacedHitCue.SlotSounds).Select(For)];
}
