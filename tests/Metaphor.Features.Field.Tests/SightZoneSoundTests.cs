using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sight-zone warning's sound (#693, by ear 2026-12-01c: the sizzle tracked well but was "an awful
/// crackling"): three smoother candidates and the old sizzle, chosen by <c>field.sightZoneSound</c>, the first candidate
/// by default, each level-matched to the sizzle and looping without a seam.</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneSoundTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly long now = 1000;

    [Fact]
    public void TheSettingReadsEachSoundAndDefaultsToThePulse()
    {
        var catalogue = SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>(), [SightZoneSounds.Choice]);

        Assert.Equal(SightZoneSound.Pulse, SightZoneSounds.From(ModSettings.Defaults));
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
    public void WithNoChoiceGivenTheWarningHoldsThePulse()
    {
        var warning = new SightZoneWarning(
            field, cues, () => now, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true));
        field.Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 1800, AiState: 8, Hp: 130,
            Sight: new EnemySight(0, 0, 1800, 0, -1, 1700, 1.1781f))];

        warning.Check();

        Assert.Equal("sight-zone-pulse.wav", cues.Now(ToneChannel.SightZone)!.Value.Sample!.Name);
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

    private static float[] Shipped(SightZoneSound sound) =>
        NavSamplesTests.Shipped.Find(SightZoneSounds.FileName(sound))!.Samples.ToArray();

    private static double Rms(float[] samples) =>
        Math.Sqrt(samples.Sum(value => (double)value * value) / samples.Length);
}
