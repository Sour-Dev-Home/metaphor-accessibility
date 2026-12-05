using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sight-zone warning's sound (#693, by ear 2026-12-01c: the sizzle tracked well but was "an awful
/// crackling"): three smoother candidates and the old sizzle, chosen by <c>field.sightZoneSound</c>, the swell
/// by default (#693), each level-matched to the sizzle and looping without a seam.</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneSoundTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly long now = 1000;

    [Fact]
    public void TheSettingReadsEachSoundAndDefaultsToTheHum()
    {
        var catalogue = SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>(), [SightZoneSounds.Choice]);

        Assert.Equal(SightZoneSound.Hum, SightZoneSounds.From(ModSettings.Defaults));
        foreach (var sound in Enum.GetValues<SightZoneSound>())
        {
            var name = SightZoneSounds.Choice.Names[(int)sound];
            Assert.Equal(sound, SightZoneSounds.From(
                ModSettings.Parse($$"""{ "field": { "sightZoneSound": "{{name}}" } }""", catalogue, _ => { })));
        }
    }

    [Theory]
    [InlineData(SightZoneSound.Pulse, "sight-zone-pulse.wav")]
    [InlineData(SightZoneSound.Thump, "sight-zone-thump.wav")]
    [InlineData(SightZoneSound.Swell, "sight-zone-swell.wav")]
    [InlineData(SightZoneSound.Sizzle, "sight-zone.wav")]
    [InlineData(SightZoneSound.Hum, "sight-zone-hum.wav")]
    public void TheWarningHoldsTheChosenSoundsFile(SightZoneSound sound, string file)
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true),
            sound: () => sound);
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1800, AiState: 8, Hp: 130,
            Sight: new EnemySight(0, 0, 1800, 0, -1, 1700, 1.1781f))];

        warning.Check();

        Assert.Equal(file, cues.Now(ToneChannel.SightZone)!.Value.Sample!.Name);
    }

    [Fact]
    public void WithNoChoiceGivenTheWarningHoldsTheHum()
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true));
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1800, AiState: 8, Hp: 130,
            Sight: new EnemySight(0, 0, 1800, 0, -1, 1700, 1.1781f))];

        warning.Check();

        Assert.Equal("sight-zone-hum.wav", cues.Now(ToneChannel.SightZone)!.Value.Sample!.Name);
    }

    // Measured as the mixer reads each file: folded to mono, RMS over the whole loop.
    [Theory]
    [InlineData(SightZoneSound.Pulse)]
    [InlineData(SightZoneSound.Thump)]
    [InlineData(SightZoneSound.Swell)]
    public void EachCandidateIsWithinHalfADecibelOfTheSizzleAndLoopsWithoutASeam(SightZoneSound sound)
    {
        var candidate = Shipped(sound);
        var sizzle = Shipped(SightZoneSound.Sizzle);

        var decibels = 20 * Math.Log10(Rms(candidate) / Rms(sizzle));
        Assert.InRange(decibels, -0.5, 0.5);
        // The sizzle's -24 dBFS from the generator, centred and summed to mono, reads about 3 dB up.
        Assert.InRange(20 * Math.Log10(Rms(sizzle)), -22, -20);
        // Across the seam it steps no further than it does anywhere inside the loop.
        var step = candidate.Zip(candidate.Skip(1), (a, b) => Math.Abs(b - a)).Max();
        Assert.True(Math.Abs(candidate[0] - candidate[^1]) <= step, $"{sound} loop seam jumped");
        Assert.True(candidate.Max(Math.Abs) < 0.9, $"{sound} peaks too near full scale");
    }

    // By ear 2026-12-03 and 2026-12-04 the swell still sounded crackly and too quiet: the hum is louder by a set amount,
    // loops without a seam, keeps clear of full scale, and has nothing noisy or sharp in it.
    [Fact]
    public void TheHumIsLouderThanTheSwellBySetDecibelsAndSmooth()
    {
        var hum = Shipped(SightZoneSound.Hum);
        var swell = Shipped(SightZoneSound.Swell);

        Assert.Equal(6, SightZoneSounds.HumLouderDecibels);
        Assert.InRange(
            20 * Math.Log10(Rms(hum) / Rms(swell)), SightZoneSounds.HumLouderDecibels - 0.5,
            SightZoneSounds.HumLouderDecibels + 0.5);
        var step = hum.Zip(hum.Skip(1), (a, b) => Math.Abs(b - a)).Max();
        Assert.True(Math.Abs(hum[0] - hum[^1]) <= step, "hum loop seam jumped");
        // No clipping: well under full scale, and a crest factor a few sines give, not a crackle's spikes.
        Assert.True(hum.Max(Math.Abs) < 0.7, "hum peaks too near full scale");
        Assert.True(hum.Max(Math.Abs) / Rms(hum) < 3, "hum has spikes");
        // No noise or aliasing: its sample-to-sample change says its energy sits below 1 kHz (a crackle or a noise
        // band reads far higher), and nothing above 2 kHz stands out of the silence.
        Assert.True(EffectiveHertz(hum) < 1000, $"hum's energy centres at {EffectiveHertz(hum):0} Hz");
        var rate = hum.Length / 2.0;
        var total = Rms(hum) * Rms(hum);
        foreach (var hertz in new[] { 2000.0, 3000, 5000, 8000, 12000, 16000 })
        {
            Assert.True(Power(hum, rate, hertz) < total * 1e-6, $"hum has energy at {hertz} Hz");
        }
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
    public void TheWarningStartsAThousandUnitsOutsideTheSight() => Assert.Equal(1000, SightZoneWarning.Margin);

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

    // The frequency a pure sine with the same ratio of first-difference RMS to RMS would have: 2 sin(πf / rate).
    private static double EffectiveHertz(float[] samples)
    {
        var steps = samples.Zip(samples.Skip(1), (a, b) => (float)(b - a)).ToArray();
        var ratio = Math.Min(2, Rms(steps) / Rms(samples));
        return Math.Asin(ratio / 2) * (samples.Length / 2.0) / Math.PI;
    }

    private static double Rms(float[] samples) =>
        Math.Sqrt(samples.Sum(value => (double)value * value) / samples.Length);
}
