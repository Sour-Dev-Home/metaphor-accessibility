using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy drone's three sounds (#2487, the maintainer's decision of 2026-12-28), chosen by
/// <c>field.sightZoneSound</c>: each a steady loop with no seam, low to middle, equally loud.</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneSoundTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From([], [SightZoneSounds.Choice]);

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly long now = 1000;

    [Fact]
    public void TheSettingReadsEachSoundAndDefaultsToTheCello()
    {
        Assert.Equal(SightZoneSound.Cello, SightZoneSounds.From(ModSettings.Defaults));
        foreach (var sound in Enum.GetValues<SightZoneSound>())
        {
            Assert.Equal(sound, SightZoneSounds.From(Saved(SightZoneSounds.Choice.Names[(int)sound])));
        }
    }

    // The pulsed sounds are gone, the inaudible marimba with them: a file that still names one gives the default, and
    // nothing says "yours stays" of a sound that didn't. An old "hum", a high shimmer, is the warm hum now.
    [Theory]
    [InlineData("marimba", SightZoneSound.Cello)]
    [InlineData("pulse", SightZoneSound.Cello)]
    [InlineData("thump", SightZoneSound.Cello)]
    [InlineData("swell", SightZoneSound.Cello)]
    [InlineData("sizzle", SightZoneSound.Cello)]
    [InlineData("hum", SightZoneSound.Hum)]
    public void ASavedPulsedSoundGivesADrone(string saved, SightZoneSound expected)
    {
        var settings = Saved(saved);

        Assert.Equal(expected, SightZoneSounds.From(settings));
        Assert.Null(settings.DefaultChange(SightZoneSounds.Choice));
    }

    private static ModSettings Saved(string name) =>
        ModSettings.Parse($$"""{ "field": { "sightZoneSound": "{{name}}" } }""", Catalogue, _ => { });

    [Theory]
    [InlineData(SightZoneSound.Cello, "enemy-drone-cello.wav")]
    [InlineData(SightZoneSound.Horn, "enemy-drone-horn.wav")]
    [InlineData(SightZoneSound.Hum, "enemy-drone-hum.wav")]
    public void TheWarningHoldsTheChosenSoundsFile(SightZoneSound sound, string file) =>
        Assert.Equal(file, Held(() => sound).Sample!.Name);

    [Fact]
    public void WithNoChoiceGivenTheWarningHoldsTheCello() =>
        Assert.Equal("enemy-drone-cello.wav", Held(null).Sample!.Name);

    private HeldTone Held(Func<SightZoneSound>? sound)
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true), sound: sound);
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1000, AiState: 8, Hp: 130)];
        warning.Check();
        return cues.Now(ToneChannel.SightZone)!.Value;
    }

    [Theory]
    [InlineData(SightZoneSound.Cello)]
    [InlineData(SightZoneSound.Horn)]
    [InlineData(SightZoneSound.Hum)]
    public void EachIsASteadyLoopWithNoSeam(SightZoneSound sound)
    {
        var loop = Shipped(sound);

        // Across the seam neither the wave nor its slope jumps further than it does inside the loop.
        var steps = loop.Zip([.. loop.Skip(1), loop[0]], (a, b) => (double)b - a).ToArray();
        var bends = steps.Zip([.. steps.Skip(1), steps[0]], (a, b) => Math.Abs(b - a)).ToArray();
        Assert.True(Math.Abs(steps[^1]) <= steps[..^1].Max(Math.Abs), $"{sound} jumps at its seam");
        Assert.True(Math.Max(bends[^1], bends[^2]) <= bends[..^2].Max(), $"{sound} bends at its seam");
        Assert.True(loop.Max(Math.Abs) < 0.95, $"{sound} peaks too near full scale");

        // Held, not struck: no tenth of a second, the seam's included, is more than a slow swell from the mean.
        var tenth = CueWave.SampleRate / 10;
        var round = loop.Concat(loop.Take(tenth)).ToArray();
        for (var at = 0; at + tenth <= round.Length; at += tenth / 2)
        {
            Assert.InRange(20 * Math.Log10(Rms(round.AsSpan(at, tenth)) / Rms(loop)), -2.5, 2);
        }
    }

    [Theory]
    [InlineData(SightZoneSound.Cello)]
    [InlineData(SightZoneSound.Horn)]
    [InlineData(SightZoneSound.Hum)]
    public void EachIsLowToMiddleWithNothingShrill(SightZoneSound sound)
    {
        var loop = Shipped(sound);
        // At the highest of the three pitches: nearly all its power under 1.5 kHz, next to none over 3.
        double Share(double hertz) => SoundLevels.PowerAbove(loop, hertz / EnemyDrone.PitchRatios.Max());

        Assert.True(Share(1500) < 0.06, $"{sound} has {Share(1500):P1} over 1.5 kHz");
        Assert.True(Share(3100) < 0.001, $"{sound} has {Share(3100):P2} over 3 kHz");
    }

    [Fact]
    public void ThreePitchesStandApartWithNoSlowBeatBetweenTheirPartials()
    {
        var pitches = EnemyDrone.PitchRatios.Select(ratio => ratio * EnemyDrone.Hertz).ToList();

        Assert.Equal(SightZoneWarning.Slots, pitches.Distinct().Count());
        Assert.All(pitches, hertz => Assert.InRange(hertz, 130, 262));
        // Any two partials of two drones either land on each other or lie too far apart to beat.
        foreach (var (a, b) in new[] { (0, 1), (0, 2), (1, 2) })
        {
            for (var n = 1; n <= 12; n++)
            {
                for (var m = 1; m <= 12; m++)
                {
                    var apart = Math.Abs((n * pitches[a]) - (m * pitches[b]));
                    Assert.True(apart < 0.01 || apart > 40, $"{n} x {pitches[a]} and {m} x {pitches[b]} beat at {apart} Hz");
                }
            }
        }
    }

    [Fact]
    public void EnemiesSoundWithinThirtyStepsThreeAtOnce()
    {
        Assert.Equal(SightZoneWarning.Range, 30 * Nearby.UnitsPerStep);
        Assert.Equal(SightZoneWarning.Slots, SonarLimits.VoicesSlider.Max);
    }

    private static float[] Shipped(SightZoneSound sound) =>
        NavSamplesTests.Shipped.Find(SightZoneSounds.FileName(sound))!.Samples.ToArray();

    private static double Rms(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var value in samples)
        {
            sum += (double)value * value;
        }
        return Math.Sqrt(sum / samples.Length);
    }
}
