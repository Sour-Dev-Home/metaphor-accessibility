using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;
using Metaphor.NavSounds;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sight-zone warning's sound (#693, by ear 2026-12-01c: the sizzle tracked well but was "an awful
/// crackling"): three smoother candidates and the old sizzle, chosen by <c>field.sightZoneSound</c>, the swell
/// by default (#693), and what each is made to be; <see cref="EnemyPulseLevelTests"/> checks how loud they are
/// played (#2487).</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneSoundTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly long now = 1000;

    [Fact]
    public void TheSettingReadsEachSoundAndDefaultsToTheMarimba()
    {
        // By ear 2026-12-05 the pulse became the default; by ear 2026-12-21 the maintainer picked the marimba (#2487).
        var catalogue = SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>()), [SightZoneSounds.Choice]);

        Assert.Equal(SightZoneSound.Marimba, SightZoneSounds.From(ModSettings.Defaults));
        foreach (var sound in Enum.GetValues<SightZoneSound>())
        {
            var name = SightZoneSounds.Choice.Names[(int)sound];
            Assert.Equal(sound, SightZoneSounds.From(
                ModSettings.Parse($$"""{ "field": { "sightZoneSound": "{{name}}" } }""", catalogue, _ => { })));
        }
    }

    // #2487: a player whose file saves a sound keeps it and is told once the marimba is now recommended; one with no
    // saved sound just gets the marimba, and says nothing.
    [Fact]
    public void ASavedPulseStaysAndIsToldTheMarimbaIsRecommended()
    {
        var catalogue = SettingCatalogue.From([], [SightZoneSounds.Choice]);
        var saved = ModSettings.Parse("""{ "field": { "sightZoneSound": "pulse" } }""", catalogue, _ => { });

        Assert.Equal(SightZoneSound.Pulse, SightZoneSounds.From(saved));
        Assert.Equal(("default-changed-field.sightZoneSound",
            "marimba is now the recommended sight zone sound. Yours stays pulse. " +
            "To try marimba, change Sight zone sound in settings."), saved.DefaultChange(SightZoneSounds.Choice));
        Assert.Null(ModSettings.Parse("{}", catalogue, _ => { }).DefaultChange(SightZoneSounds.Choice));
    }

    [Theory]
    [InlineData(SightZoneSound.Pulse, "sight-zone-pulse.wav")]
    [InlineData(SightZoneSound.Thump, "sight-zone-thump.wav")]
    [InlineData(SightZoneSound.Swell, "sight-zone-swell.wav")]
    [InlineData(SightZoneSound.Sizzle, "sight-zone.wav")]
    [InlineData(SightZoneSound.Hum, "sight-zone-hum.wav")]
    [InlineData(SightZoneSound.Marimba, "sight-zone-marimba.wav")]
    public void TheWarningHoldsTheChosenSoundsFile(SightZoneSound sound, string file)
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true),
            sound: () => sound);
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1000, AiState: 8, Hp: 130,
            Sight: new EnemySight(0, 0, 1000, 0, -1, 1700, 1.1781f))];

        warning.Check();

        Assert.Equal(file, cues.Now(ToneChannel.SightZone)!.Value.Sample!.Name);
    }

    [Fact]
    public void WithNoChoiceGivenTheWarningHoldsTheMarimba()
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true));
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1000, AiState: 8, Hp: 130,
            Sight: new EnemySight(0, 0, 1000, 0, -1, 1700, 1.1781f))];

        warning.Check();

        Assert.Equal("sight-zone-marimba.wav", cues.Now(ToneChannel.SightZone)!.Value.Sample!.Name);
    }

    // Measured as the mixer reads each file: folded to mono, RMS over the whole loop.
    [Theory]
    [InlineData(SightZoneSound.Pulse, 0)]
    [InlineData(SightZoneSound.Thump, SightZoneRecipes.ThumpLouderDecibels)]
    [InlineData(SightZoneSound.Swell, SightZoneRecipes.SwellLouderDecibels)]
    public void EachCandidateIsItsSetDecibelsFromTheSizzleAndLoopsWithoutASeam(SightZoneSound sound, double louder)
    {
        var candidate = Shipped(sound);
        var sizzle = Shipped(SightZoneSound.Sizzle);

        var decibels = 20 * Math.Log10(Rms(candidate) / Rms(sizzle));
        Assert.InRange(decibels, louder - 0.5, louder + 0.5);
        // The sizzle's -24 dBFS from the generator, centred and summed to mono, reads about 3 dB up.
        Assert.InRange(20 * Math.Log10(Rms(sizzle)), -22, -20);
        // Across the seam it steps no further than it does anywhere inside the loop.
        var step = candidate.Zip(candidate.Skip(1), (a, b) => Math.Abs(b - a)).Max();
        Assert.True(Math.Abs(candidate[0] - candidate[^1]) <= step, $"{sound} loop seam jumped");
        // Only the start is played (#2487).
        Assert.True(candidate.Take(SightZoneWarning.PulseMilliseconds * 44100 / 1000).Max(Math.Abs) < 0.9, $"{sound} peaks too near full scale");
    }

    // #2487: the marimba plays only the pulse's 0.4 s, so it is matched to the pulse over those, not over the 2 s file;
    // it fits them and ends in silence with no click, and stays clear of full scale.
    [Fact]
    public void TheMarimbaIsSetFromThePulsesLevelOverTheFirstFourHundredMillisecondsAndEndsSilent()
    {
        var marimba = Shipped(SightZoneSound.Marimba);
        var pulse = Shipped(SightZoneSound.Pulse);
        var played = SightZoneWarning.PulseMilliseconds * 44100 / 1000;

        var decibels = 20 * Math.Log10(Rms(marimba.Take(played).ToArray()) / Rms(pulse.Take(played).ToArray()));
        Assert.Equal(SightZoneRecipes.MarimbaLouderDecibels, decibels, 0.1);
        Assert.All(marimba.Skip(played), sample => Assert.Equal(0f, sample));
        // The last played samples have faded out.
        Assert.True(marimba.Skip(played - 20).Take(20).Max(Math.Abs) < 1e-3, "marimba doesn't fade out");
        Assert.True(marimba.Max(Math.Abs) < 0.9, "marimba peaks too near full scale");
        // Two notes, the second 0.17 s after the first and lower: each strike's own peak stands clear of the silence.
        Assert.True(marimba.Skip(7497).Take(900).Max(Math.Abs) > 0.05, "no second strike");
    }

    // By ear 2026-12-03 and 2026-12-04 the swell still sounded crackly and too quiet: the hum is louder by a set amount,
    // loops without a seam, keeps clear of full scale, and has nothing noisy or sharp in it. #1159 moved it up to
    // 2.5-4 kHz, out of the music's busy 100 Hz-1 kHz, trimmed so its A-weighted loudness stays where it was.
    [Fact]
    public void TheHumIsLouderThanTheSizzleBySetDecibelsAndSmooth()
    {
        var hum = Shipped(SightZoneSound.Hum);
        var sizzle = Shipped(SightZoneSound.Sizzle);

        Assert.Equal(6, SightZoneSounds.HumLouderDecibels);
        var louder = SightZoneSounds.HumLouderDecibels + SightZoneRecipes.HumTrimDecibels;
        Assert.InRange(20 * Math.Log10(Rms(hum) / Rms(sizzle)), louder - 0.5, louder + 0.5);
        var step = hum.Zip(hum.Skip(1), (a, b) => Math.Abs(b - a)).Max();
        Assert.True(Math.Abs(hum[0] - hum[^1]) <= step, "hum loop seam jumped");
        // No clipping: well under full scale, and a crest factor a few sines give, not a crackle's spikes.
        Assert.True(hum.Max(Math.Abs) < 0.7, "hum peaks too near full scale");
        Assert.True(hum.Max(Math.Abs) / Rms(hum) < 3, "hum has spikes");
        // Pure sines in the music's quiet 2.5-4 kHz: its partials hold nearly all its power (the rest is the slow
        // shimmer's sidebands, under a hertz away), and nothing in the busy range below or the air above stands out of
        // the silence. Measured on the recipe, before its soft start (#2487).
        Assert.All(SightZoneRecipes.HumHertz, hertz => Assert.InRange(hertz, 2500, 4000));
        var rate = hum.Length / 2.0;
        var steady = SightZoneRecipes.Hum().Select(value => (float)value).ToArray();
        var total = Rms(steady) * Rms(steady);
        Assert.True(SightZoneRecipes.HumHertz.Sum(hertz => 2 * Power(steady, rate, hertz) / steady.Length) > total * 0.9);
        foreach (var hertz in new[] { 110.0, 220, 440, 659.5, 880, 1000, 2000, 5000, 8000, 12000, 16000 })
        {
            Assert.True(Power(steady, rate, hertz) < total * 1e-6, $"hum has energy at {hertz} Hz");
        }
    }

    // The trim is the A-weighting (IEC 61672-1) gap between #1600's A4/E5/A5 hum and the new partials, at their levels,
    // so the move up keeps the loudness the warning's curve was set for rather than its raw RMS.
    [Fact]
    public void TheHumsTrimMatchesItsOldAWeightedLoudness()
    {
        var old = AWeighted([(440, 1), (659.5, 0.36), (880, 0.09)]);
        var now = AWeighted(
            SightZoneRecipes.HumHertz.Zip(SightZoneRecipes.HumLevels, (hertz, level) => (hertz, level * level)));

        Assert.InRange(SightZoneRecipes.HumTrimDecibels, old - now - 0.25, old - now + 0.25);
    }

    // A power-weighted mean of the A-weighting curve over (hertz, power) partials, in decibels.
    private static double AWeighted(IEnumerable<(double Hertz, double Power)> partials)
    {
        var list = partials.ToList();
        var weighted = list.Sum(p => p.Power * Math.Pow(10, AWeighting(p.Hertz) / 10));
        return 10 * Math.Log10(weighted / list.Sum(p => p.Power));
    }

    // IEC 61672-1's A-weighting in decibels.
    private static double AWeighting(double f)
    {
        var f2 = f * f;
        var middle = Math.Sqrt((f2 + (107.7 * 107.7)) * (f2 + (737.9 * 737.9)));
        var r = 12194.0 * 12194 * f2 * f2 / ((f2 + (20.6 * 20.6)) * middle * (f2 + (12194.0 * 12194)));
        return (20 * Math.Log10(r)) + 2.0;
    }

    // By ear 2026-12-01d the unpitched swell "sounds too much like white noise": its chord must stand out of the breath.
    [Fact]
    public void TheSwellHasAChordBodyThatStandsOutOfItsBreath()
    {
        var swell = Shipped(SightZoneSound.Swell);
        var rate = swell.Length / 2.0;
        var noiseFloor = Power(swell, rate, 320);

        foreach (var hertz in SightZoneRecipesChord)
        {
            var decibels = 10 * Math.Log10(Power(swell, rate, hertz) / noiseFloor);
            Assert.True(decibels > 10, $"{hertz} Hz stands only {decibels:0.0} dB over its neighbour");
        }
        // Clear of the wall noise's band (110 to 220 Hz) and of the sonar's people sound (330 Hz).
        Assert.All(SightZoneRecipesChord, hertz => Assert.InRange(hertz, 250, 700));
    }

    [Fact]
    public void EnemiesPulseWithinThirtyStepsThreeAtOnce()
    {
        Assert.Equal(SightZoneWarning.Range, 30 * Nearby.UnitsPerStep);
        Assert.Equal(SightZoneWarning.Slots, SonarLimits.VoicesSlider.Max);
    }

    private static readonly double[] SightZoneRecipesChord = [294, 370, 441, 588];

    // Signal power at one frequency over the whole loop (a Goertzel-style single-bin sum).
    private static double Power(float[] samples, double rate, double hertz)
    {
        double re = 0, im = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            var angle = 2 * Math.PI * hertz * i / rate;
            re += samples[i] * Math.Cos(angle);
            im += samples[i] * Math.Sin(angle);
        }
        return ((re * re) + (im * im)) / samples.Length;
    }

    private static float[] Shipped(SightZoneSound sound) =>
        NavSamplesTests.Shipped.Find(SightZoneSounds.FileName(sound))!.Samples.ToArray();

    private static double Rms(float[] samples) =>
        Math.Sqrt(samples.Sum(value => (double)value * value) / samples.Length);
}
