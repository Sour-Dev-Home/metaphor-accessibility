using Metaphor.Core.Cues;
using Metaphor.Features.Battle;
using Metaphor.NavSounds;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy hit slot sounds (#855): one file per slot, each slot n with n pips on its own note, higher
/// for each later slot, and each as loud as the enemy hit cue it stands in for.</summary>
[Trait("Category", "Unit")]
public sealed class HitSlotSoundsTests
{
    public static TheoryData<int> Slots => [.. Enumerable.Range(0, PlacedHitCue.SlotSounds)];

    [Fact]
    public void EachSlotHasOneGeneratedFileOfItsName()
    {
        var rendered = NavSoundSet.Render().Select(sound => sound.Name).ToHashSet();

        Assert.Equal(PlacedHitCue.SlotSounds, HitSlotRecipes.All.Count);
        Assert.All(Enumerable.Range(0, PlacedHitCue.SlotSounds), index =>
        {
            Assert.Equal(PlacedHitCue.FileName(index), HitSlotRecipes.All[index].Name);
            Assert.Contains(PlacedHitCue.FileName(index), rendered);
        });
    }

    [Theory]
    [MemberData(nameof(Slots))]
    public void EachSlotIsLevelMatchedToTheEnemyHitCue(int index)
    {
        // The brief of #855: level-matched to the battle hit cue, within 1.5 dB RMS (as #186's strike-in-reach cue).
        var tone = CueWave.Samples(CueCatalogue.For(Cue.EnemyHit), 100).Select(s => s / 32768.0).ToArray();
        var gap = 20 * Math.Log10(Rms(HitSlotRecipes.All[index].Render()) / Rms(tone));

        Assert.InRange(gap, -1.5, 1.5);
    }

    [Theory]
    [MemberData(nameof(Slots))]
    public void EachSlotStartsAndEndsSilentAndStaysUnclipped(int index)
    {
        var recipe = HitSlotRecipes.All[index];
        var samples = recipe.Render();

        // Each 15 ms gap is 661.5 frames, rounded down.
        var frames = HitSlotRecipes.Milliseconds(index) * Synth.SampleRate / 1000;
        Assert.InRange(samples.Length, frames - index, frames);
        Assert.Equal(0, samples[0]);
        Assert.Equal(0, samples[^1]);
        // A sine's loudest sample falls just short of its peak, between the grid's samples.
        Assert.InRange(samples.Max(Math.Abs), recipe.Peak * 0.99, recipe.Peak);
        Assert.InRange(recipe.Peak, 0.1, 0.97);
    }

    [Fact]
    public void EachLaterSlotHasOneMorePipOnAHigherNote()
    {
        var rendered = HitSlotRecipes.All.Select(recipe => recipe.Render()).ToList();

        Assert.Equal(1, Pips(rendered[0]));
        for (var index = 1; index < rendered.Count; index++)
        {
            Assert.Equal(index + 1, Pips(rendered[index]));
            Assert.True(
                Crossings(rendered[index]) > Crossings(rendered[index - 1]),
                $"slot {index + 1} is no higher than slot {index}");
        }
    }

    [Fact]
    public void TheLastSlotEndsBeforeHalfASecond() =>
        Assert.True(HitSlotRecipes.Milliseconds(PlacedHitCue.SlotSounds - 1) < 500);

    private static double Rms(double[] samples) => Math.Sqrt(samples.Sum(s => s * s) / samples.Length);

    // Zero crossings in the first 20 ms, as a pitch measure.
    private static int Crossings(double[] samples) =>
        Enumerable.Range(0, 20 * Synth.SampleRate / 1000).Count(i => samples[i] < 0 != samples[i + 1] < 0);

    // Pips as sounding stretches after at least 5 ms of silence (or the start).
    private static int Pips(double[] samples)
    {
        var silence = 5 * Synth.SampleRate / 1000;
        var pips = 0;
        var quiet = silence;
        foreach (var sample in samples)
        {
            if (Math.Abs(sample) < 1e-6)
            {
                quiet++;
                continue;
            }
            if (quiet >= silence)
            {
                pips++;
            }
            quiet = 0;
        }
        return pips;
    }
}
