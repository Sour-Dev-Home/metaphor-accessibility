using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>How loud the enemy drone is where it reaches the device (#2487): the 0.4 s marimba before it left the mixer
/// about 16 dB under the sonar and could not be heard by ear on 2026-12-28, though every volume constant looked right.
/// </summary>
[Trait("Category", "Unit")]
public sealed class EnemyDroneLevelTests
{
    private const float HalfAngle = 1.1781f;
    private static readonly int Master = ModSettings.Defaults.SoundCueVolume;

    // Long enough for the glide in and one of the drone's slow swells: 4 s.
    private const int Slots = 200;

    private static readonly NavSamples Samples = new(NavSamplesTests.Shipped, () => true, () => SampledSounds.Set);

    // The loudest of the sonar's kinds at full volume, as "Hear the sounds" plays them, and their mean.
    private static readonly Lazy<double> SonarLevel = new(() => Enum.GetValues<SonarKind>()
        .Average(kind => SoundLevels.Weighted(SoundLevels.Render(
            Slots, Master, (ToneChannel.Sonar, new HeldTone(Sonar.Hertz(kind), 0, 100, Samples.For(kind)))))));

    // What the field holds for these enemies, through the feature itself.
    private static (ToneChannel, HeldTone)[] Field(SightZoneSound sound, bool hrtf, params FieldUnit[] enemies)
    {
        var cues = new ChannelCues();
        new SightZoneWarning(
            new NavField { Units = enemies }, cues, () => 1000, () => true, samples: Samples, sound: () => sound,
            hrtf: () => hrtf).Check();
        return [.. cues.Calls.Select(call => (call.Channel, call.Tone!.Value))];
    }

    private static FieldUnit Unaware(float distance) => new(FieldKind.Enemy, 0, 0, distance, AiState: 8, Hp: 130);

    private static FieldUnit Seeing(float x, float distance) => new(FieldKind.Enemy, x, 0, distance, AiState: 8, Hp: 130,
        Sight: new EnemySight(x, 0, distance, 0, -1, 1700, HalfAngle));

    private static double Level(params (ToneChannel, HeldTone)[] tones) =>
        SoundLevels.Weighted(SoundLevels.Render(Slots, Master, tones));

    [Theory]
    [InlineData(SightZoneSound.Cello)]
    [InlineData(SightZoneSound.Horn)]
    [InlineData(SightZoneSound.Hum)]
    public void ANearUnawareEnemyIsAboutAsLoudAsTheSonar(SightZoneSound sound)
    {
        foreach (var hrtf in new[] { false, true })
        {
            Assert.InRange(Level(Field(sound, hrtf, Unaware(100))) - SonarLevel.Value, -3.5, 3.5);
        }
    }

    [Fact]
    public void ANearUnawareEnemyIsNoQuieterThanANearSonarSoundInTheField()
    {
        // The sonar's nearest sounds play at sonarLoudest there, 70 by default, not at full volume.
        var sonar = SonarLevel.Value + (40 * Math.Log10(SonarLimits.LoudestSlider.Default / 100.0));

        Assert.InRange(Level(Field(SightZoneSound.Cello, false, Unaware(100))) - sonar, 0, 6.5);
    }

    [Fact]
    public void TheToneWithTheSoundFilesOffIsAsLoudToo() =>
        Assert.InRange(
            Level(Field(SightZoneSound.Cello, false, Unaware(100))) -
                Level((ToneChannel.SightZone, new HeldTone(EnemyDrone.Hertz, 0, EnemyDrone.NearVolume, EnemyDrone.Tone, true))),
            -3, 3);

    [Theory]
    [InlineData(SightZoneSound.Cello)]
    [InlineData(SightZoneSound.Horn)]
    [InlineData(SightZoneSound.Hum)]
    public void ItFallsWithDistanceAndRisesClearlyOnceSeen(SightZoneSound sound)
    {
        var near = Level(Field(sound, true, Unaware(0)));
        var mid = Level(Field(sound, true, Unaware(1500)));
        var far = Level(Field(sound, true, Unaware(3000)));
        var seen = Level(Field(sound, true, Seeing(0, 1500)));

        Assert.InRange(near - mid, 3, 6);
        Assert.InRange(near - far, 8, 11);
        Assert.InRange(seen - near, 5, 8);
        // Still over the level the sonar gives a thing at its far edge by default.
        Assert.True(far > SonarLevel.Value + (40 * Math.Log10(SonarLimits.QuietestSlider.Default / 100.0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThreeThatSeeYouWithTwoWallsStayUnderTheLimiter(bool hrtf)
    {
        var frames = SoundLevels.Render(Slots, Master,
        [
            .. Field(SightZoneSound.Cello, hrtf, Seeing(-300, 500), Seeing(0, 600), Seeing(300, 700)),
            (ToneChannel.Wall, new HeldTone(100, 0, 100, WallNoise.Loop(WallDirection.Ahead), Loops: true)),
            (ToneChannel.WallLeft, new HeldTone(100, -1, 100, WallNoise.Loop(WallDirection.Left), Loops: true)),
        ]);

        // Below the knee nothing is squeezed, let alone clipped; speech is mixed in by Windows after this.
        Assert.True(frames.Max(sample => Math.Abs((int)sample)) < CueMixer.LimiterKnee);
    }
}
