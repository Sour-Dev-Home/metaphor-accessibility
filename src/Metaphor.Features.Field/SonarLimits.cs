using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar's pacing and loudness (#1110), every value a player setting so it can be turned back up. The
/// maintainer heard the old defaults (2 things per kind, a 2 s loop, volume up to 85) as too fast and too loud.
/// </summary>
/// <param name="PerKind">The most things of one kind sounded at once.</param>
/// <param name="Voices">The most things sounded at once, up to <see cref="Sonar.MaxVoices"/>.</param>
/// <param name="LoopMilliseconds">How often each sound comes round.</param>
/// <param name="SpacingMilliseconds">The least time between the starts of two sounds in one loop.</param>
/// <param name="SoundMilliseconds">How long each sound lasts, fading in and out.</param>
/// <param name="Loudest">The volume at <see cref="Beacon.ArrivalDistance"/> or nearer.</param>
/// <param name="Quietest">The volume at the sonar's range (<see cref="RangeSteps"/>).</param>
/// <param name="ExitEvery">Exits sound once every this many loops (#1085), the other kinds every loop.</param>
/// <param name="PitchSemitones">Shifts every sonar sound's playback pitch by this many semitones (#1085).</param>
/// <param name="Grid">Times the voices on <see cref="SonarGrid"/>'s shared beat grid instead of
/// <see cref="LoopMilliseconds"/> (#1085, testing as <see cref="FieldFeature.SonarGrid"/>).</param>
/// <param name="PickupVoice">Pickups play their own voice (#1584, <see cref="FieldFeature.PickupVoice"/>); off, they
/// sound as objects.</param>
/// <param name="EnemyVoice">Enemies sound (#1583, testing as <see cref="FieldFeature.EnemyVoice"/>).</param>
/// <param name="PickupVolume">The pickup voice's share of the sonar's volume, in percent.</param>
/// <param name="EnemyVolume">The enemy voice's share of the sonar's volume, in percent.</param>
/// <param name="EnemyRange">How far, on the ground, an enemy still sounds, in game units.</param>
/// <param name="Sampled">The sampled sounds play (<see cref="SampledSounds.On"/>, sound set 3): exits sound every loop,
/// whatever <see cref="ExitEvery"/> says, and the nearest exit in range keeps a slot (#636).</param>
/// <param name="EnemyPulseRange">How far, on the ground, the enemy pulse (<see cref="SightZoneWarning"/>) covers an
/// enemy, in game units; an enemy inside it gets the pulse only, no enemy voice (#1762). 0 with the pulse off.</param>
/// <param name="EnemyPulseHeight">How far above or below the player the pulse still covers an enemy.</param>
public readonly record struct SonarLimits(
    int PerKind, int Voices, int LoopMilliseconds, int SpacingMilliseconds, int SoundMilliseconds, int Loudest,
    int Quietest, int ExitEvery = 2, int PitchSemitones = 0, bool Grid = false, bool PickupVoice = true,
    bool EnemyVoice = false, int PickupVolume = 100, int EnemyVolume = 100, double EnemyRange = 1500,
    bool Sampled = false, double EnemyPulseRange = 0, double EnemyPulseHeight = 0)
{
    /// <summary>The settings file's <c>limits.field.pickupVoiceVolume</c> (#1584): the pickup voice's share of the
    /// sonar's volume.</summary>
    public static SliderLimit PickupVolumeSlider { get; } = new("field", "pickupVoiceVolume", 100, 0, 100, 5)
    {
        Spoken = "Pickup voice volume",
        Description = "How loud the sonar's pickup voice (`pickupVoice`) is, in percent of the sonar's volume.",
        Order = 100,
    };

    /// <summary>The settings file's <c>limits.field.enemyVoiceVolume</c> (#1583): the enemy voice's share of the
    /// sonar's volume.</summary>
    public static SliderLimit EnemyVolumeSlider { get; } = new("field", "enemyVoiceVolume", 100, 0, 100, 5)
    {
        Spoken = "Enemy voice volume",
        Description = "How loud the sonar's enemy voice (`enemyVoice`) is, in percent of the sonar's volume.",
        Order = 101,
    };

    /// <summary>The settings file's <c>limits.field.enemyVoiceRange</c> (#1583), in steps: 15 by default, within the
    /// 2000-unit sight zones the 2026-12-01c log reads (<c>capture zone ... radius=2000.00</c>), so only enemies close
    /// enough to matter sound. The mod's own choice.</summary>
    public static SliderLimit EnemyRangeSteps { get; } = new("field", "enemyVoiceRange", 15, 3, 40, 1)
    {
        Spoken = "Enemy voice range",
        Description = "How far away, in steps, an enemy still sounds in the sonar (`enemyVoice`). Never past the " +
            "sonar's own range.",
        Order = 102,
    };

    /// <summary>The settings file's <c>limits.field.sonarRange</c> (#1085), in steps: the sonar's own range, a little
    /// wider than the nearby list's 30 by default, so widening it leaves the list alone.</summary>
    public static SliderLimit RangeSteps { get; } = new("field", "sonarRange", 40, 5, 60, 5)
    {
        Spoken = "Sonar range",
        Description = "How far the sonar (`sonar`) listens, in steps. The nearby list has its own range.",
        Order = 95,
    };

    /// <summary>The sonar range <paramref name="settings"/> give, in game units.</summary>
    public static double RangeFrom(ModSettings settings) => RangeSteps.From(settings) * Nearby.UnitsPerStep;

    /// <summary>The settings file's <c>limits.field.sonarExitEvery</c> (#1085): the long exit tone every second loop
    /// by default, so it doesn't crowd the others. The short sampled exit sound plays every loop (#636).</summary>
    public static SliderLimit ExitEverySlider { get; } = new("field", "sonarExitEvery", 2, 1, 4, 1)
    {
        Spoken = "Sonar exit loops",
        Description = "Exits sound in the sonar (`sonar`) once every this many loops; people and objects every loop. " +
            "With the sampled sounds (sound set 3) exits sound every loop.",
        Order = 99,
    };

    /// <summary>The settings file's <c>limits.field.sonarPitch</c> (#1085), in semitones: moves the sonar off a key
    /// that clashes with the music, at playback, without changing the sound files.</summary>
    public static SliderLimit PitchSlider { get; } = new("field", "sonarPitch", 0, -6, 6, 1)
    {
        Spoken = "Sonar pitch",
        Description = "Shifts every sonar (`sonar`) sound up or down by this many semitones, 0 unchanged, for when " +
            "it clashes with the music. Walls aren't affected.",
        Order = 99,
    };

    /// <summary>The playback rate the pitch shift gives: 2 to the power of a twelfth per semitone.</summary>
    public double PitchRatio => Math.Pow(2, PitchSemitones / 12.0);

    /// <summary>How many loops apart <paramref name="kind"/> sounds: <see cref="ExitEvery"/> for exits, 1 for the
    /// others and for every kind with <see cref="Sampled"/>; never below 1.</summary>
    public int Every(SonarKind kind) => kind == SonarKind.Exits && !Sampled ? Math.Max(1, ExitEvery) : 1;

    /// <summary>The settings file's <c>limits.field.sonarPerKind</c>.</summary>
    public static SliderLimit PerKindSlider { get; } = new("field", "sonarPerKind", 2, 1, 2, 1)
    {
        Spoken = "Sonar sounds per kind",
        Description = "The most things of one kind (people, objects, exits) the sonar (`sonar`) sounds at once.",
        Order = 91,
    };

    /// <summary>The settings file's <c>limits.field.sonarVoices</c>.</summary>
    public static SliderLimit VoicesSlider { get; } = new("field", "sonarVoices", 3, 1, 3, 1)
    {
        Spoken = "Sonar sounds at once",
        Description = "The most things the sonar (`sonar`) sounds at once, nearest first.",
        Order = 92,
    };

    /// <summary>The settings file's <c>limits.field.sonarLoop</c>, in seconds.</summary>
    public static SliderLimit LoopSeconds { get; } = new("field", "sonarLoop", 3, 3, 8, 1)
    {
        Spoken = "Sonar loop seconds",
        Description = "How many seconds pass before each sonar (`sonar`) sound comes round again. At least 3, so " +
            "three sounds of up to a second each always fit one spacing apart.",
        Order = 93,
    };

    /// <summary>The settings file's <c>limits.field.sonarSpacing</c>, in milliseconds.</summary>
    public static SliderLimit Spacing { get; } = new("field", "sonarSpacing", 1000, 300, 1000, 100)
    {
        Spoken = "Sonar spacing",
        Description = "The least time between the starts of two sonar (`sonar`) sounds in one loop, in milliseconds.",
        Order = 94,
    };

    /// <summary>The settings file's <c>limits.field.sonarLength</c>, in milliseconds.</summary>
    public static SliderLimit Length { get; } = new("field", "sonarLength", 500, 200, 1000, 100)
    {
        Spoken = "Sonar sound length",
        Description = "How long each sonar (`sonar`) sound lasts, fading in and out, in milliseconds.",
        Order = 96,
    };

    /// <summary>The settings file's <c>limits.field.sonarLoudest</c>.</summary>
    public static SliderLimit LoudestSlider { get; } = new("field", "sonarLoudest", 70, 20, 100, 5)
    {
        Spoken = "Sonar loudest volume",
        Description = "How loud the sonar (`sonar`) is for a thing close by, within the sound cue volume.",
        Order = 97,
    };

    /// <summary>The settings file's <c>limits.field.sonarQuietest</c>.</summary>
    public static SliderLimit QuietestSlider { get; } = new("field", "sonarQuietest", 14, 0, 60, 2)
    {
        Spoken = "Sonar quietest volume",
        Description = "How loud the sonar (`sonar`) is for a thing at the edge of its range.",
        Order = 98,
    };

    /// <summary>The sliders, for the field's settings list.</summary>
    public static IReadOnlyList<SliderLimit> Sliders { get; } =
        [PerKindSlider, VoicesSlider, LoopSeconds, Spacing, Length, LoudestSlider, QuietestSlider, ExitEverySlider,
            PitchSlider, RangeSteps, PickupVolumeSlider, EnemyVolumeSlider, EnemyRangeSteps];

    /// <summary>The defaults, as set before any settings file.</summary>
    public static SonarLimits Default => From(ModSettings.Defaults);

    /// <summary>The limits <paramref name="settings"/> give.</summary>
    public static SonarLimits From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            PerKindSlider.From(settings), VoicesSlider.From(settings), LoopSeconds.From(settings) * 1000,
            Spacing.From(settings), Length.From(settings), LoudestSlider.From(settings), QuietestSlider.From(settings),
            ExitEverySlider.From(settings), PitchSlider.From(settings), settings.IsOn(FieldFeature.SonarGrid),
            settings.IsOn(FieldFeature.PickupVoice), settings.IsOn(FieldFeature.EnemyVoice),
            PickupVolumeSlider.From(settings), EnemyVolumeSlider.From(settings),
            EnemyRangeSteps.From(settings) * Nearby.UnitsPerStep, SampledSounds.On(settings),
            settings.IsOn(FieldFeature.SightZones) ? SightZoneWarning.Range : 0,
            SightZoneWarning.Height.From(settings));
    }
}
